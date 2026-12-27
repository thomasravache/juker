using System.CommandLine;
using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Features.CheckSongs;

namespace Juker.Modules.Catalog.Cli;

/// <summary><c>juker admin check-catalog</c>: confere na hora as músicas importadas (SPEC-0038).</summary>
internal sealed class CheckCatalogCommand(ICommandHandler<CheckSongsCommand, CheckCount> check) : IAdminCommand
{
    public Command Create(AdminConsole console)
    {
        var command = new Command("check-catalog", "Confere no YouTube as músicas do catálogo");
        command.SetAction((_, ct) => RunAsync(console, ct));
        return command;
    }

    private async Task<int> RunAsync(AdminConsole console, CancellationToken ct)
    {
        var count = await check.Handle(new CheckSongsCommand(OnlyDue: false), ct).ConfigureAwait(false);
        if (count.IsFailure)
        {
            await console.Error.WriteLineAsync(count.Error!.Message).ConfigureAwait(false);
            return 1;
        }

        await console.Out.WriteLineAsync(CheckSummary.Text(count.Value)).ConfigureAwait(false);
        return 0;
    }
}
