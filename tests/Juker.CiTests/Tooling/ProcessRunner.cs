using System.Diagnostics;

namespace Juker.CiTests.Tooling;

/// <summary>Executa um processo filho, a partir da raiz do repositório se ninguém disser outra pasta, e devolve a saída completa.</summary>
internal static class ProcessRunner
{
    /// <param name="fileName">O programa.</param>
    /// <param name="arguments">Os argumentos, um por item: nenhum shell os lê.</param>
    /// <param name="cancellationToken">Cancelar encerra o processo e os filhos dele.</param>
    /// <param name="workingDirectory">A pasta em que ele roda.</param>
    /// <param name="environment">O ambiente inteiro do processo; sem ele, vale o de quem testa.</param>
    /// <param name="input">O que ele lê na entrada; sem isso, a entrada é a de quem testa.</param>
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        CancellationToken cancellationToken,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environment = null,
        string? input = null)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory ?? RepositoryPaths.Root,
            RedirectStandardInput = input is not null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (environment is not null)
        {
            startInfo.Environment.Clear();
            foreach (var (name, value) in environment)
            {
                startInfo.Environment[name] = value;
            }
        }

        using var process = new Process { StartInfo = startInfo };
        process.Start();
        var standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var standardError = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            if (input is not null)
            {
                await WriteInputAsync(process, input);
            }

            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return new ProcessResult(process.ExitCode, await standardOutput, await standardError);
    }

    private static async Task WriteInputAsync(Process process, string input)
    {
        try
        {
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // Ele saiu sem ler tudo: o que importa é o que respondeu.
        }
    }
}
