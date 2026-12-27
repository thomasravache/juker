using System.CommandLine;
using Juker.Infrastructure.Cli;

namespace Juker.Host.Alerts;

/// <summary><c>juker admin test-alert</c>: manda uma mensagem de teste e diz se ela chegou (SPEC-0008).</summary>
internal sealed class TestAlertCommand(AlertSender sender) : IAdminCommand
{
    private const string Text = "Teste do Juker: os avisos chegam aqui.";

    public Command Create(AdminConsole console)
    {
        var command = new Command("test-alert", "Manda uma mensagem de teste para o endereço dos avisos e diz se ela chegou");
        command.SetAction((_, ct) => RunAsync(console, ct));
        return command;
    }

    private async Task<int> RunAsync(AdminConsole console, CancellationToken ct)
    {
        var error = sender.Address.Error;
        if (error is null && await sender.SendAsync(Text, ct).ConfigureAwait(false) is { } reason)
        {
            error = $"O aviso não chegou: {reason}";
        }

        if (error is not null)
        {
            await console.Error.WriteLineAsync(error).ConfigureAwait(false);
            return 1;
        }

        await console.Out.WriteLineAsync("Aviso de teste enviado.").ConfigureAwait(false);
        return 0;
    }
}
