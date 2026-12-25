using System.Diagnostics;

namespace Juker.IntegrationTests.Cli;

/// <summary>
/// Roda o <c>Juker.Host.dll</c> da pasta de saída dos testes num processo próprio, em <c>Production</c>, como no bar. O
/// processo é sempre encerrado: no fim, no prazo ou quando o teste falha.
/// </summary>
internal static class HostProcess
{
    // Só contra impasse: o comando leva poucos segundos.
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    public static async Task<HostProcessResult> RunAsync(
        string connectionString, LocalPort listenOn, CancellationToken cancellationToken, params string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(listenOn);
        ArgumentNullException.ThrowIfNull(arguments);

        using var process = new Process { StartInfo = StartInfo(connectionString, listenOn, arguments) };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Timeout);

        process.Start();
        try
        {
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var error = process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            return new HostProcessResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"O Juker.Host {string.Join(' ', arguments)} não terminou em {Timeout}.", exception);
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

    private static ProcessStartInfo StartInfo(string connectionString, LocalPort listenOn, string[] arguments)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Juker.Host.dll"));
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment.Remove("DOTNET_ENVIRONMENT");
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        startInfo.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{listenOn.Number}";
        startInfo.Environment["ConnectionStrings__juker"] = connectionString;
        startInfo.Environment["Juker__PublicUrl"] = "https://juker.test";
        startInfo.Environment["Juker__Contact"] = "teste";

        // O coletor de lixo de servidor reserva memória por núcleo; para um comando curto não faz falta.
        startInfo.Environment["DOTNET_gcServer"] = "0";
        return startInfo;
    }
}
