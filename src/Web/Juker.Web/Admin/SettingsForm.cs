using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Juker.Modules.Venues.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Juker.Web.Admin;

/// <summary>
/// Os campos de "Ajustes" como texto, para a página devolver o que a pessoa digitou (SPEC-0040). Cada um tem o nome da
/// propriedade de <see cref="VenueSettings"/> que ele muda; o que faltou no formulário é nulo.
/// </summary>
public sealed record SettingsForm(
    string? Name,
    string? ComandaMin,
    string? ComandaMax,
    string? MaxPendingPerComanda,
    string? MaxVideoMinutes,
    string? RepeatMinutes,
    string? VotesToRemove,
    string? ExternalSearchesPerComanda)
{
    // Fora de todos os limites: o que não é número recebe o erro do próprio campo.
    private const int NotANumber = -1;

    /// <summary>Se a caixa "Modo karaokê" está marcada. O navegador não envia a desmarcada: sem ela, o bar fica sem karaokê (SPEC-0055).</summary>
    public bool Karaoke { get; init; }

    /// <summary>Os gêneros marcados em "Gêneros que o bar toca" (SPEC-0057). Nenhum: o bar toca de tudo.</summary>
    public Genres Genres { get; init; }

    /// <summary>Se a caixa "Aceitar também músicas do YouTube, de qualquer gênero" está marcada (SPEC-0057).</summary>
    public bool ExternalSongsOfAnyGenre { get; init; }

    /// <summary>
    /// O <c>visto</c>: o resumo das regras que a página mostrou ao abrir, para não salvar por cima da mudança de outra pessoa
    /// (SPEC-0050). Depois de um erro de campo, continua o que veio no formulário.
    /// </summary>
    public string? Seen { get; init; }

    /// <summary>As regras em vigor.</summary>
    public static SettingsForm Of(VenueInfo venue, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(rules);

        var form = new SettingsForm(
            venue.Name,
            TextOf(rules.ComandaMin),
            TextOf(rules.ComandaMax),
            TextOf(rules.MaxPendingPerComanda),
            TextOf(rules.MaxVideoDuration.TotalMinutes),
            TextOf(rules.RepeatWindow.TotalMinutes),
            TextOf(rules.VotesToRemove),
            TextOf(rules.ExternalSearchesPerComanda))
        {
            Karaoke = rules.Karaoke,
            Genres = rules.Genres,
            ExternalSongsOfAnyGenre = rules.ExternalSongsOfAnyGenre,
        };
        return form with { Seen = form.Summarize() };
    }

    /// <summary>O ASP.NET chama este método para dar à rota o parâmetro deste tipo. Campo a mais fica de fora.</summary>
    public static async ValueTask<SettingsForm> BindAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);

        var form = await http.ReadFieldsAsync().ConfigureAwait(false);
        return new SettingsForm(
            form["nome"],
            form["comandaDe"],
            form["comandaAte"],
            form["porComanda"],
            form["minutosMusica"],
            form["minutosRepetir"],
            form["votosTirar"],
            form["buscas"])
        {
            Karaoke = IsChecked(form["karaoke"]),
            Genres = GenresOf(form["genero"]),
            ExternalSongsOfAnyGenre = IsChecked(form["qualquerGenero"]),
            Seen = form["visto"],
        };
    }

    /// <summary>O que foi digitado, para a conferência de <see cref="VenueSettings.FindErrors"/> decidir.</summary>
    public VenueSettings ToSettings() => new()
    {
        Name = Name ?? "",
        ComandaMin = NumberOf(ComandaMin),
        ComandaMax = NumberOf(ComandaMax),
        MaxPendingPerComanda = NumberOf(MaxPendingPerComanda),
        MaxVideoMinutes = NumberOf(MaxVideoMinutes),
        RepeatMinutes = NumberOf(RepeatMinutes),
        VotesToRemove = NumberOf(VotesToRemove),
        ExternalSearchesPerComanda = NumberOf(ExternalSearchesPerComanda),
        Karaoke = Karaoke,
        Genres = Genres,
        ExternalSongsOfAnyGenre = ExternalSongsOfAnyGenre,
    };

    // Uma regra por linha, com o nome no fim: só ele poderia ter uma quebra de linha.
    private string Summarize() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(
        '\n',
        ComandaMin,
        ComandaMax,
        MaxPendingPerComanda,
        MaxVideoMinutes,
        RepeatMinutes,
        VotesToRemove,
        ExternalSearchesPerComanda,
        Karaoke ? "1" : "0",
        GenreList.Write(Genres),
        ExternalSongsOfAnyGenre ? "1" : "0",
        Name))));

    // Só algarismos, como no comando venue.
    private static int NumberOf(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : NotANumber;

    private static string TextOf(double number) => number.ToString(CultureInfo.InvariantCulture);

    private static bool IsChecked(string? value) => string.Equals(value, "1", StringComparison.Ordinal);

    // Um valor por vez: o que não está na lista, que a página nunca manda, fica de fora sem levar os outros.
    private static Genres GenresOf(StringValues slugs) =>
        slugs.Aggregate(Genres.None, (genres, slug) => genres | (GenreList.Read(slug ?? "") ?? Genres.None));
}
