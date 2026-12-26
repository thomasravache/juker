namespace Juker.IntegrationTests.Package;

/// <summary>Como terminou um script do pacote ou um comando do Docker, com o stdout e o stderr separados.</summary>
internal sealed record ScriptResult(int ExitCode, string Output, string Error)
{
    /// <summary>Tudo o que apareceu na tela, para a mensagem da asserção.</summary>
    public string Screen => $"{Output}\n{Error}";
}
