using System.Globalization;
using Juker.Modules.Venues.Contracts;
using Microsoft.AspNetCore.Http;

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

    /// <summary>As regras em vigor.</summary>
    public static SettingsForm Of(VenueInfo venue, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(rules);

        return new SettingsForm(
            venue.Name,
            TextOf(rules.ComandaMin),
            TextOf(rules.ComandaMax),
            TextOf(rules.MaxPendingPerComanda),
            TextOf(rules.MaxVideoDuration.TotalMinutes),
            TextOf(rules.RepeatWindow.TotalMinutes),
            TextOf(rules.VotesToRemove),
            TextOf(rules.ExternalSearchesPerComanda));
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
            form["buscas"]);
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
    };

    // Só algarismos, como no comando venue.
    private static int NumberOf(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : NotANumber;

    private static string TextOf(double number) => number.ToString(CultureInfo.InvariantCulture);
}
