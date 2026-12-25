using System.CommandLine;
using Juker.Infrastructure.Cli;

namespace Juker.IntegrationTests.Cli;

/// <summary>O comando <c>eco</c>: repete a entrada no resultado.</summary>
internal sealed class EchoCommand : IAdminCommand
{
    public Command Create(AdminConsole console)
    {
        var command = new Command("eco", "Repete a entrada");
        command.SetAction(async (_, cancellationToken) =>
        {
            await console.Out.WriteLineAsync(await console.In.ReadToEndAsync(cancellationToken));
            return 0;
        });
        return command;
    }
}
