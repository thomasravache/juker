using System.Globalization;

namespace Juker.Modules.Venues.Contracts;

/// <summary>A lista dos gêneros e a leitura do texto deles, a mesma na planilha e nos comandos (SPEC-0056, seção 6).</summary>
public static class GenreList
{
    // Sem ligar para maiúscula nem acento, também quando ele é um caractere separado da letra.
    private static readonly StringComparer SameLetters =
        StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    /// <summary>Os 14 gêneros, na ordem da tabela da SPEC-0056.</summary>
    public static IReadOnlyList<GenreName> All { get; } =
    [
        new(Genres.Rock, "rock", "Rock"),
        new(Genres.Pop, "pop", "Pop"),
        new(Genres.Sertanejo, "sertanejo", "Sertanejo"),
        new(Genres.Samba, "samba", "Samba e pagode"),
        new(Genres.Mpb, "mpb", "MPB"),
        new(Genres.Forro, "forro", "Forró e piseiro"),
        new(Genres.Funk, "funk", "Funk"),
        new(Genres.Rap, "rap", "Rap e trap"),
        new(Genres.Electronic, "eletronica", "Eletrônica"),
        new(Genres.Reggae, "reggae", "Reggae"),
        new(Genres.Axe, "axe", "Axé"),
        new(Genres.Brega, "brega", "Brega e arrocha"),
        new(Genres.Gospel, "gospel", "Gospel"),
        new(Genres.BluesJazz, "blues-jazz", "Blues e jazz"),
    ];

    /// <summary>
    /// Os gêneros de um texto separado por vírgula, sem ligar para acento, maiúscula, repetição e espaço nas pontas. Vazio:
    /// <see cref="Genres.None"/>. Nulo se algum deles não está na lista.
    /// </summary>
    public static Genres? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (string.IsNullOrWhiteSpace(text))
        {
            return Genres.None;
        }

        var genres = Genres.None;
        foreach (var slug in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (All.FirstOrDefault(genre => SameLetters.Equals(genre.Slug, slug)) is not { } known)
            {
                return null;
            }

            genres |= known.Genre;
        }

        return genres;
    }

    /// <summary>O texto que <see cref="Read"/> lê de volta, na ordem da tabela: <c>rock,pop</c>.</summary>
    public static string Write(Genres genres) =>
        string.Join(',', All.Where(genre => genres.HasFlag(genre.Genre)).Select(genre => genre.Slug));
}
