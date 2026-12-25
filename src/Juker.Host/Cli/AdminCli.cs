namespace Juker.Host.Cli;

/// <summary>Encaixe dos comandos <c>juker admin</c> no <c>Program.cs</c>; a SPEC-0034 preenche.</summary>
internal static class AdminCli
{
    /// <summary>Se o processo foi chamado para rodar um comando, e não para servir as telas.</summary>
    public static bool IsRequested(string[] args) => false;

    /// <summary>Roda o comando e devolve o código de saída do processo.</summary>
    public static Task<int> RunAsync(WebApplication app, string[] args) => Task.FromResult(0);
}
