using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Juker.Infrastructure.Cli;

/// <summary>Executor dos comandos de administração: o mesmo no terminal, na rota de teste e no <c>JukerApiFactory</c>.</summary>
public sealed class AdminCommandRunner(IServiceScopeFactory scopes, ILogger<AdminCommandRunner> logger)
{
    private static readonly Action<ILogger, Exception?> LogCommandFailed =
        LoggerMessage.Define(LogLevel.Error, new EventId(1, nameof(LogCommandFailed)), "Um comando de administração quebrou");

    /// <summary>Roda um comando num escopo próprio e devolve 0 ou 1. Os argumentos vêm sem o <c>admin</c>.</summary>
    public async Task<int> RunAsync(string[] args, AdminConsole console, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(console);

        try
        {
            var scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var exitCode = await InvokeAsync(scope.ServiceProvider.GetServices<IAdminCommand>(), args, console, cancellationToken)
                    .ConfigureAwait(false);
                return exitCode == 0 ? 0 : 1;
            }
        }
        catch (Exception exception)
        {
            return await FailAsync(exception, console).ConfigureAwait(false);
        }
    }

    /// <summary>Mostra só a mensagem da falha, guarda a pilha no log e devolve 1, o código de saída.</summary>
    public async Task<int> FailAsync(Exception exception, AdminConsole console)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(console);

        LogCommandFailed(logger, exception);
        await console.Error.WriteLineAsync($"Algo deu errado: {exception.Message}").ConfigureAwait(false);
        return 1;
    }

    private static Task<int> InvokeAsync(
        IEnumerable<IAdminCommand> commands, string[] args, AdminConsole console, CancellationToken cancellationToken)
    {
        // Command, e não RootCommand, que traria junto o --version e as diretivas entre colchetes.
        var root = new Command("admin", "Comandos de administração do Juker") { new HelpOption() };
        foreach (var command in commands)
        {
            root.Add(command.Create(console));
        }

        // Sem o leitor de arquivos de resposta: valor que começa com @ é texto comum.
        var parsing = new ParserConfiguration { ResponseFileTokenReplacer = null };
        var invocation = new InvocationConfiguration
        {
            Output = console.Out,
            Error = console.Error,
            EnableDefaultExceptionHandler = false,
        };

        // Sem comando: a lista deles, com saída 1.
        root.SetAction(async (_, token) =>
        {
            await root.Parse(["--help"], parsing).InvokeAsync(invocation, token).ConfigureAwait(false);
            return 1;
        });

        var parsed = root.Parse(args, parsing);
        if (parsed.Action is ParseErrorAction refusal)
        {
            refusal.ShowHelp = false;
            refusal.ShowTypoCorrections = false;
        }

        return parsed.InvokeAsync(invocation, cancellationToken);
    }
}
