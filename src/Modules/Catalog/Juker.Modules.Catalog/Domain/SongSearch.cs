using System.Text;
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Domain;

/// <summary>A regra da busca: quais músicas o texto acha e em que ordem (SPEC-0015, seção 6).</summary>
public static class SongSearch
{
    private const int MinCharacters = 2;
    private const int MaxCharacters = 80;
    private const int MaxResults = 20;
    private const int MinPrefix = 3;
    private const int MinLettersForSlip = 4;

    private enum Match
    {
        None,
        Close,
        Same,
    }

    /// <summary>A parte do texto que vale: sem os espaços das pontas e só até o limite.</summary>
    public static string Trim(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        if (trimmed.Length <= MaxCharacters)
        {
            return trimmed;
        }

        // Um emoji ocupa duas posições: cortado no meio, deixaria de ser texto válido.
        return char.IsHighSurrogate(trimmed[MaxCharacters - 1]) ? trimmed[..(MaxCharacters - 1)] : trimmed[..MaxCharacters];
    }

    /// <summary>Se o texto tem o que buscar: 2 caracteres ou mais, com alguma palavra. Sem isso, a busca não vai para o log.</summary>
    public static bool HasWords(string text) => TypedWords(text).Length > 0;

    /// <summary>
    /// O texto sem acento, maiúscula nem pontuação: dois textos com a mesma chave são a mesma busca. Vazio quando não há o que
    /// buscar, com menos de 2 caracteres que contam.
    /// </summary>
    public static string KeyOf(string text)
    {
        var key = string.Join(' ', Words(PlainText.Of(Trim(text))));
        return key.Length < MinCharacters ? "" : key;
    }

    /// <summary>Até 20 músicas, na ordem em que aparecem para o cliente.</summary>
    /// <param name="text">O texto como foi digitado.</param>
    /// <param name="karaokeOnly">Só as do tipo <see cref="MediaKind.Karaoke"/>.</param>
    /// <param name="songs">As músicas que tocam no bar, em qualquer ordem.</param>
    public static IReadOnlyList<MediaItem> Find(string text, bool karaokeOnly, IReadOnlyList<MediaItem> songs)
    {
        ArgumentNullException.ThrowIfNull(songs);

        var typed = TypedWords(text);
        if (typed.Length == 0)
        {
            return [];
        }

        return
        [
            .. songs
                .Where(song => !karaokeOnly || song.Kind == MediaKind.Karaoke)
                .Select(song => Compare(typed, song))
                .OfType<Candidate>()
                .OrderByDescending(found => found.Words)
                .ThenByDescending(found => found.SameWords)
                .ThenBy(found => found.Title, StringComparer.Ordinal)
                .ThenBy(found => found.Artist, StringComparer.Ordinal)
                .ThenBy(found => found.Song.Kind)
                .ThenBy(found => found.Song.ExternalId, StringComparer.Ordinal)
                .Take(MaxResults)
                .Select(found => found.Song),
        ];
    }

    private static string[] TypedWords(string text)
    {
        var trimmed = Trim(text);
        return trimmed.Length < MinCharacters ? [] : [.. Words(PlainText.Of(trimmed)).Distinct(StringComparer.Ordinal)];
    }

    // Nulo: a música não tem palavras bastantes do texto.
    private static Candidate? Compare(string[] typed, MediaItem song)
    {
        var title = PlainText.Of(song.Title);
        var artist = PlainText.Of(song.Artist);
        List<string> words = [.. SongWords(title), .. SongWords(artist)];

        var found = 0;
        var same = 0;
        var hasLongWord = false;
        foreach (var word in typed)
        {
            var match = Compare(word, words);
            if (match == Match.None)
            {
                continue;
            }

            found++;
            same += match == Match.Same ? 1 : 0;
            hasLongWord |= word.Length >= MinLettersForSlip;
        }

        var isEnough = found == typed.Length || (hasLongWord && found * 2 >= typed.Length);
        return isEnough ? new Candidate(song, title, artist, found, same) : null;
    }

    private static Match Compare(string typed, List<string> words)
    {
        var best = Match.None;
        foreach (var word in words)
        {
            if (string.Equals(word, typed, StringComparison.Ordinal))
            {
                return Match.Same;
            }

            if ((typed.Length >= MinPrefix && word.StartsWith(typed, StringComparison.Ordinal))
                || (typed.Length >= MinLettersForSlip && IsOneSlipAway(typed, word)))
            {
                best = Match.Close;
            }
        }

        return best;
    }

    /// <summary>Se duas palavras diferentes ficam iguais com uma letra trocada, a mais, a menos, ou duas vizinhas invertidas.</summary>
    private static bool IsOneSlipAway(ReadOnlySpan<char> typed, ReadOnlySpan<char> word)
    {
        if (Math.Abs(typed.Length - word.Length) > 1)
        {
            return false;
        }

        // Do primeiro ponto em que elas são diferentes em diante.
        var start = typed.CommonPrefixLength(word);
        typed = typed[start..];
        word = word[start..];
        if (typed.Length != word.Length)
        {
            return typed.Length > word.Length ? typed[1..].SequenceEqual(word) : word[1..].SequenceEqual(typed);
        }

        return typed[1..].SequenceEqual(word[1..])
            || (typed.Length > 1 && typed[0] == word[1] && typed[1] == word[0] && typed[2..].SequenceEqual(word[2..]));
    }

    // Na música, pedaços sem espaço entre eles também valem juntos: "ac/dc" tem "ac", "dc" e "acdc".
    private static IEnumerable<string> SongWords(string plain)
    {
        foreach (var chunk in plain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = Words(chunk);
            foreach (var piece in pieces)
            {
                yield return piece;
            }

            if (pieces.Count > 1)
            {
                yield return string.Concat(pieces);
            }
        }
    }

    // As sequências de letras e números; todo o resto separa palavras.
    private static List<string> Words(string plain)
    {
        var words = new List<string>();
        var start = 0;
        var position = 0;
        foreach (var rune in plain.EnumerateRunes())
        {
            var next = position + rune.Utf16SequenceLength;
            if (!Rune.IsLetter(rune) && !Rune.IsNumber(rune))
            {
                if (position > start)
                {
                    words.Add(plain[start..position]);
                }

                start = next;
            }

            position = next;
        }

        if (position > start)
        {
            words.Add(plain[start..]);
        }

        return words;
    }

    /// <summary>Uma música que o texto acha, com o que decide o lugar dela.</summary>
    /// <param name="Title">O título, sem acento nem maiúscula.</param>
    /// <param name="Artist">O artista, sem acento nem maiúscula.</param>
    /// <param name="Words">Quantas das palavras digitadas ela tem.</param>
    /// <param name="SameWords">Quantas são iguais, sem erro nem pedaço.</param>
    private sealed record Candidate(MediaItem Song, string Title, string Artist, int Words, int SameWords);
}
