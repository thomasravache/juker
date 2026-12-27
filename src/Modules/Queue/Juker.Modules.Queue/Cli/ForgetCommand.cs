using System.CommandLine;
using System.Globalization;
using Juker.Infrastructure.Cli;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Queue.Cli;

/// <summary><c>juker admin forget</c>: apaga, a pedido, o que uma comanda deixou numa noite que já acabou (SPEC-0039).</summary>
internal sealed class ForgetCommand(IVenuesModule venues, IQueueModule queue, ISessionsModule sessions, TimeProvider time) : IAdminCommand
{
    private const string VenueNotFound = "Não achei esse bar.";
    private const string InvalidDate = "Data inválida: use AAAA-MM-DD.";
    private const string InvalidComanda = "Comanda inválida.";
    private const string NightNotOver = "Essa noite ainda não acabou.";

    // Tudo como texto: valor errado recebe o erro da própria opção, e não o do leitor de comandos.
    private readonly Option<string> _venue = new("--venue") { Description = "O slug do bar", Required = true };
    private readonly Option<string> _date = new("--date") { Description = "O dia em que a noite começou, como 2030-01-01", Required = true };
    private readonly Option<string> _comanda = new("--comanda") { Description = "O número da comanda", Required = true };

    public Command Create(AdminConsole console)
    {
        var command = new Command("forget", "Apaga o que uma comanda deixou numa noite que já acabou") { _venue, _date, _comanda };
        command.SetAction((parse, ct) => RunAsync(parse, console, ct));
        return command;
    }

    private static async Task<int> RefuseAsync(AdminConsole console, string error)
    {
        await console.Error.WriteLineAsync(error).ConfigureAwait(false);
        return 1;
    }

    private static string TextOf(int requests, int entries, int comanda, DateOnly night)
    {
        var whose = string.Create(CultureInfo.InvariantCulture, $"da comanda {comanda} em {night:dd/MM/yyyy}.");
        return requests + entries == 0
            ? $"Nada guardado {whose}"
            : $"Apagado: {Count(requests, "pedido", "pedidos")} e {Count(entries, "entrada", "entradas")} {whose}";
    }

    private static string Count(int number, string one, string many) =>
        string.Create(CultureInfo.InvariantCulture, $"{number} {(number == 1 ? one : many)}");

    private async Task<int> RunAsync(ParseResult parse, AdminConsole console, CancellationToken ct)
    {
        if (await venues.FindBySlugAsync(parse.GetRequiredValue(_venue), ct).ConfigureAwait(false) is not { } venue)
        {
            return await RefuseAsync(console, VenueNotFound).ConfigureAwait(false);
        }

        if (!DateOnly.TryParseExact(
            parse.GetRequiredValue(_date), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
        {
            return await RefuseAsync(console, InvalidDate).ConfigureAwait(false);
        }

        // Sem conferir a faixa do bar: ela pode ter mudado depois daquela noite.
        if (!int.TryParse(parse.GetRequiredValue(_comanda), NumberStyles.None, CultureInfo.InvariantCulture, out var comanda)
            || comanda < 1)
        {
            return await RefuseAsync(console, InvalidComanda).ConfigureAwait(false);
        }

        var rules = await venues.GetRulesAsync(venue.Id, ct).ConfigureAwait(false);
        if (night >= rules.NightOf(time.GetUtcNow()))
        {
            return await RefuseAsync(console, NightNotOver).ConfigureAwait(false);
        }

        // Cada módulo apaga o seu, numa transação dele. Se o comando cai entre os dois, rodar de novo termina: por isso as entradas
        // são apagadas mesmo quando não há pedido nenhum.
        var requests = await queue.ForgetAsync(venue.Id, night, comanda, ct).ConfigureAwait(false);
        var entries = await sessions.ForgetAsync(venue.Id, night, comanda, ct).ConfigureAwait(false);
        await console.Out.WriteLineAsync(TextOf(requests, entries, comanda, night)).ConfigureAwait(false);
        return 0;
    }
}
