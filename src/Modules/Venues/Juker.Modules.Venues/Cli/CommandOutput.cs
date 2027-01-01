using System.Globalization;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Features.ListStaff;
using Juker.Modules.Venues.Features.SaveStaff;
using Juker.Modules.Venues.Features.SaveVenue;

namespace Juker.Modules.Venues.Cli;

/// <summary>O texto que <c>venue</c> e <c>staff</c> mostram quando dão certo (SPEC-0011, seção 6), sem quebra de linha no fim.</summary>
public static class CommandOutput
{
    /// <param name="staff">A equipe, já em ordem de usuário.</param>
    /// <param name="publicUrl">O endereço do site, ou nulo: aí sai só o caminho.</param>
    public static string Venue(VenueOutcome outcome, VenueInfo venue, VenueRules rules, IReadOnlyList<StaffLine> staff, string? publicUrl)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(staff);

        var title = outcome switch
        {
            VenueOutcome.Created => "Bar criado",
            VenueOutcome.Changed => "Bar alterado",
            _ => "Bar",
        };
        var team = staff.Count == 0 ? "ninguém ainda" : string.Join(", ", staff.Select(Person));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"""
            {title}: {Bar(venue)}

            Regras da noite
              Comandas: {rules.ComandaMin} a {rules.ComandaMax}
              Músicas esperando por comanda: {rules.MaxPendingPerComanda}
              Duração máxima do vídeo: {rules.MaxVideoDuration.TotalMinutes} min
              Espera para repetir uma música: {rules.RepeatWindow.TotalMinutes} min
              Virada da noite: {rules.NightCutoff:HH:mm}
              Buscas no YouTube por comanda: {rules.ExternalSearchesPerComanda}
              Votos contra que tiram a música da fila: {rules.VotesToRemove}{(rules.VotesToRemove == 0 ? " (desligado)" : "")}
              Modo karaokê: {(rules.Karaoke ? "ligado" : "desligado")}
              Gêneros: {GenresOf(rules)}

            Link do cliente: {publicUrl}/b/{venue.Slug}
            Equipe: {team}
            """);
    }

    /// <param name="password">A senha gerada, com os hifens.</param>
    /// <param name="publicUrl">O endereço do site, ou nulo: aí sai só o caminho.</param>
    public static string Staff(StaffOutcome outcome, VenueInfo venue, StaffLine person, string password, string? publicUrl)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(person);

        var created = outcome == StaffOutcome.Created;
        var output =
            $"""
            {(created ? "Usuário criado" : "Senha nova")}: {Person(person)}
            Bar: {Bar(venue)}
            Senha: {password}
            Painel: {publicUrl}/admin/entrar

            Guarde a senha agora: ela não aparece de novo.
            """;
        return created ? output : output + "\nQuem estava no painel com esse usuário precisa entrar de novo.";
    }

    // Sem gênero escolhido, o bar já aceita o YouTube como o resto: a linha dele só aparece com algum.
    private static string GenresOf(VenueRules rules) => rules.Genres == Genres.None
        ? "todos"
        : $"{NamesOf(rules.Genres)}\n  YouTube de qualquer gênero: {(rules.ExternalSongsOfAnyGenre ? "sim" : "não")}";

    private static string NamesOf(Genres genres) =>
        string.Join(", ", GenreList.All.Where(genre => genres.HasFlag(genre.Genre)).Select(genre => genre.Name));

    private static string Bar(VenueInfo venue) => $"{venue.Name} ({venue.Slug})";

    private static string Person(StaffLine person) => $"{person.UserName} ({person.Name})";
}
