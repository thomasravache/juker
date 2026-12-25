using System.CommandLine;
using System.Globalization;
using Juker.Infrastructure.Cli;

namespace Juker.IntegrationTests.Cli;

/// <summary>O comando <c>dobro</c>, exemplo da SPEC-0034 (seção 6), que também conta as execuções.</summary>
internal sealed class DoubleCommand(ExecutedCommands executed) : IAdminCommand
{
    public Command Create(AdminConsole console)
    {
        var n = new Option<int>("--n") { Description = "Número de 1 a 10", Required = true };
        n.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int>() is < 1 or > 10)
            {
                result.AddError("--n vai de 1 a 10.");
            }
        });
        var command = new Command("dobro", "Mostra o dobro do número") { n };
        command.SetAction(async (parse, cancellationToken) =>
        {
            executed.Add();
            await console.Out.WriteLineAsync((parse.GetValue(n) * 2).ToString(CultureInfo.InvariantCulture));
            return 0;
        });
        return command;
    }
}
