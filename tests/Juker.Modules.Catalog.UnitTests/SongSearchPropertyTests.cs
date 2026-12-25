using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SongSearchPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 1_000;

    private const int LongestWord = 12;
    private const string Punctuation = "-/.,!?'";

    // Cada letra com acento e, na mesma posição, a mesma sem acento.
    private const string Accented = "áàâãéêíóôõúüçñÁÀÂÃÉÊÍÓÔÕÚÜÇÑ";
    private const string Plain = "aaaaeeiooouucnAAAAEEIOOOUUCN";

    private enum Slip
    {
        Changed,
        Extra,
        Missing,
        Swapped,
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-06")]
    public void Musica_e_achada_pelo_proprio_titulo_com_um_erro_numa_palavra()
    {
        var checkedSlips = new Dictionary<Slip, int>();
        var cut = 0;

        // Dado títulos com um erro numa palavra, que continua com 4 letras ou mais
        Typos.Array[Cases].Sample(
            typos =>
            {
                foreach (var (title, typed, slip, others) in typos)
                {
                    // Menos de 20 no catálogo: o limite da resposta não esconde a música
                    var song = Songs.Song(title, "Artista");
                    MediaItem[] songs = [.. others.Select(other => Songs.Song(other, "Artista")), song];

                    SongSearch.Find(typed, karaokeOnly: false, songs)
                        .Should().Contain(song, "\"{0}\" é \"{1}\" com um erro ({2})", typed, title, slip);

                    checkedSlips[slip] = checkedSlips.GetValueOrDefault(slip) + 1;
                    cut += typed.Length > 80 ? 1 : 0;
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: typos => $"{typos.Length} títulos");

        // E os casos passaram pelos quatro erros e por texto cortado nos 80 caracteres
        checkedSlips.Should().HaveCount(4);
        checkedSlips.Values.Should().AllSatisfy(count => count.Should().BeGreaterThan(Cases / 10));
        cut.Should().BePositive();
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-07")]
    public void Maiuscula_acento_e_pontuacao_no_texto_digitado_nao_mudam_o_resultado()
    {
        var changed = 0;
        var found = 0;

        Rewrites.Array[Cases].Sample(
            rewrites =>
            {
                foreach (var (titles, typed, rewritten) in rewrites)
                {
                    MediaItem[] songs = [.. titles.Select(title => Songs.Song(title, "Artista"))];

                    // Quando o texto e a versão dele são procurados no mesmo catálogo, então a resposta é a mesma, na mesma ordem
                    var expected = SongSearch.Find(typed, karaokeOnly: false, songs);
                    SongSearch.Find(rewritten, karaokeOnly: false, songs)
                        .Should().Equal(expected, "\"{0}\" é \"{1}\" escrito de outro jeito", rewritten, typed);

                    changed += string.Equals(typed, rewritten, StringComparison.Ordinal) ? 0 : 1;
                    found += expected.Count > 1 ? 1 : 0;
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: rewrites => $"{rewrites.Length} textos");

        // E os textos mudaram mesmo, e acharam músicas para comparar
        changed.Should().BeGreaterThan(Cases / 2);
        found.Should().BeGreaterThan(Cases / 2);
    }

    private static Gen<char> Letter { get; } =
        Gen.Frequency((6, Gen.Char['a', 'z']), (2, Gen.Char['A', 'Z']), (1, Gen.Char['0', '9']), (2, Gen.Char[Accented]));

    // Um espaço, uma pontuação colada ("AC/DC") ou as duas coisas.
    private static Gen<string> Separator { get; } = Gen.Frequency(
        (4, Gen.Const(" ")),
        (1, Gen.Char[Punctuation].Select(mark => mark.ToString())),
        (1, Gen.Char[Punctuation].Select(mark => $"{mark} ")),
        (1, Gen.Char[Punctuation].Select(mark => $" {mark} ")));

    private static Gen<string> Title { get; } =
        from words in Word(1, LongestWord).Array[1, 6]
        from separators in Separator.Array[words.Length]
        select Join(words, separators);

    // Mais cinco palavras quaisquer, ou cinco compridas, para o texto passar dos 80 caracteres.
    private static Gen<string[]> OtherWords { get; } =
        Gen.Frequency((9, Word(1, LongestWord).Array[0, 5]), (1, Word(LongestWord, LongestWord).Array[5]));

    private static Gen<(string Title, string Typed, Slip Slip, string[] Others)> Typos { get; } =
        from slip in Gen.Enum<Slip>()
        from word in Word(ShortestWord(slip), LongestWord)
        from position in Gen.Int[0, LongestWord]
        from letter in Letter
        from others in OtherWords
        from at in Gen.Int[0, others.Length]
        from separators in Separator.Array[others.Length + 1]
        from catalog in Title.Array[0, 10]
        select (
            Join([.. others[..at], word, .. others[at..]], separators),
            Join([.. others[..at], Misspell(word, slip, position, letter), .. others[at..]], separators),
            slip,
            catalog);

    // Títulos que repetem palavras entre si, para a busca achar vários e a ordem contar.
    private static Gen<(string[] Titles, string Typed, string Rewritten)> Rewrites { get; } =
        from vocabulary in Word(1, LongestWord).Array[3, 6]
        from titles in TitleFrom(vocabulary).Array[1, 25]
        from typed in TitleFrom(vocabulary)
        from choices in Gen.Int[0, 27].Array[typed.Length]
        select (titles, typed, string.Concat(typed.Zip(choices, Rewrite)));

    private static Gen<string> Word(int shortest, int longest) =>
        Letter.Array[shortest, longest].Select(letters => new string(letters));

    private static Gen<string> TitleFrom(string[] vocabulary) =>
        from words in Gen.OneOf(vocabulary).Array[1, 6]
        from separators in Separator.Array[words.Length]
        select Join(words, separators);

    // Com o erro, a palavra tem de continuar com 4 letras.
    private static int ShortestWord(Slip slip) => slip switch
    {
        Slip.Extra => 3,
        Slip.Missing => 5,
        _ => 4,
    };

    private static string Misspell(string word, Slip slip, int position, char letter)
    {
        var last = position % (word.Length - 1);
        var any = position % word.Length;
        return slip switch
        {
            Slip.Changed => $"{word[..any]}{letter}{word[(any + 1)..]}",
            Slip.Extra => word.Insert(position % (word.Length + 1), letter.ToString()),
            Slip.Missing => word.Remove(any, 1),
            _ => $"{word[..last]}{word[last + 1]}{word[last]}{word[(last + 2)..]}",
        };
    }

    // Uma escolha por caractere: trocar a maiúscula, tirar o acento e qual pontuação entra no lugar da que está lá.
    private static char Rewrite(char symbol, int choice)
    {
        if (Punctuation.Contains(symbol, StringComparison.Ordinal))
        {
            return Punctuation[choice % Punctuation.Length];
        }

        var accent = Accented.IndexOf(symbol, StringComparison.Ordinal);
        var letter = accent >= 0 && choice % 2 == 0 ? Plain[accent] : symbol;
        return choice / 2 % 2 == 0 ? letter : FlipCase(letter);
    }

    private static char FlipCase(char letter) =>
        char.IsUpper(letter) ? char.ToLowerInvariant(letter) : char.ToUpperInvariant(letter);

    private static string Join(string[] words, string[] separators) =>
        string.Concat(words.Zip(separators, (word, separator) => word + separator)).TrimEnd();
}
