#pragma warning disable RS0030 // Console é a entrada e a saída dos comandos de administração (ADR-0014, regra 3)
using Juker.Infrastructure.Cli;

namespace Juker.Host.Cli;

/// <summary>Os comandos <c>juker admin</c> no terminal (SPEC-0034).</summary>
internal static class AdminCli
{
    /// <summary>Se o processo foi chamado para rodar um comando, e não para servir as telas.</summary>
    public static bool IsRequested(string[] args) => args is ["admin", ..];

    /// <summary>Atualiza o banco, roda o comando e devolve o código de saída do processo.</summary>
    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        // Descartar o app no fim é o que faz as últimas linhas de log saírem.
        await using (app.ConfigureAwait(false))
        {
            var console = new AdminConsole(Console.In, Console.Out, Console.Error);
            var runner = app.Services.GetRequiredService<AdminCommandRunner>();
            try
            {
                await app.PrepareDatabaseAsync().ConfigureAwait(false);
            }
            catch (InvalidOperationException exception)
            {
                return await runner.FailAsync(exception, console).ConfigureAwait(false);
            }

            return await runner.RunAsync(args[1..], console, CancellationToken.None).ConfigureAwait(false);
        }
    }
}
