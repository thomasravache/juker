using System.Diagnostics;
using System.Globalization;
using AwesomeAssertions;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Roda um processo filho do pacote. Ele não herda as variáveis de quem já usa o Juker nesta máquina, as do MSBuild nem as do
/// <c>dotnet test</c> de fora, e é sempre encerrado. Prazo esgotado vira resultado, e não exceção: a asserção mostra o que já tinha
/// saído na tela.
/// </summary>
internal static class ChildProcess
{
    /// <summary>
    /// Começo de um <c>bash -c</c> que vira o comando recebido, dono de um grupo de processos. E com os sinais no padrão: quem
    /// roda os testes em segundo plano os deixa com o INT ignorado, e o Bash não consegue tratar um sinal assim.
    /// </summary>
    public const string OwnGroup = """exec env --default-signal=INT,TERM,HUP setsid "$@" """;

    private const int TimedOut = -1;

    // Só contra impasse. A primeira subida monta a imagem do Juker e pode baixar as três imagens públicas.
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(9);

    private static readonly string[] NotInherited = ["JUKER_", "YOUTUBE_", "MSBuild", "COMPOSE_", "TESTINGPLATFORM_"];

    public static async Task<ScriptResult> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken,
        byte[]? input = null,
        IReadOnlyDictionary<string, string>? environment = null,
        Func<int, Task>? whileRunning = null)
    {
        using var process = new Process { StartInfo = StartInfo(fileName, arguments, workingDirectory, environment) };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);

        process.Start();
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await WriteAsync(process, input ?? [], deadline.Token);
            if (whileRunning is not null)
            {
                await whileRunning(process.Id);
            }

            await process.WaitForExitAsync(deadline.Token);
            return new ScriptResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            return new ScriptResult(TimedOut, await output, $"{await error}\n[{fileName} não terminou em {Deadline}]");
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
    }

    /// <summary>
    /// Manda o sinal a um script iniciado com <see cref="OwnGroup"/> e a tudo o que ele pôs para rodar, como o Ctrl+C do terminal.
    /// </summary>
    public static async Task SignalGroupAsync(string signal, int script, CancellationToken cancellationToken)
    {
        var group = string.Create(CultureInfo.InvariantCulture, $"-{script}");
        var result = await RunAsync("kill", [$"-{signal}", "--", group], Path.GetTempPath(), cancellationToken);
        result.ExitCode.Should().Be(0, "o sinal {0} precisa chegar. Tela:\n{1}", signal, result.Screen);
    }

    private static ProcessStartInfo StartInfo(
        string fileName, IEnumerable<string> arguments, string workingDirectory, IReadOnlyDictionary<string, string>? environment)
    {
        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        var inherited = startInfo.Environment.Keys
            .Where(key => NotInherited.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        foreach (var key in inherited)
        {
            startInfo.Environment.Remove(key);
        }

        // O atualizar.sh monta a imagem com o dotnet: nenhum servidor de compilação pode ficar segurando a saída depois dele.
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        startInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        startInfo.Environment["UseSharedCompilation"] = "false";
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        startInfo.Environment["DOTNET_NOLOGO"] = "1";
        foreach (var (key, value) in environment ?? new Dictionary<string, string>(StringComparer.Ordinal))
        {
            startInfo.Environment[key] = value;
        }

        return startInfo;
    }

    private static async Task WriteAsync(Process process, byte[] input, CancellationToken cancellationToken)
    {
        try
        {
            await process.StandardInput.BaseStream.WriteAsync(input, cancellationToken);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // O script recusou e terminou antes de ler a resposta.
        }
    }
}
