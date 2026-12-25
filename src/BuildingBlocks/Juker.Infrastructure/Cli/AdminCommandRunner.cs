#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0034): lança NotImplementedException até a implementação
namespace Juker.Infrastructure.Cli;

/// <summary>Executor dos comandos de administração: o mesmo no terminal, na rota de teste e no <c>JukerApiFactory</c>.</summary>
public sealed class AdminCommandRunner
{
    /// <summary>Roda um comando num escopo próprio e devolve 0 ou 1. Os argumentos vêm sem o <c>admin</c>.</summary>
    public Task<int> RunAsync(string[] args, AdminConsole console, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
