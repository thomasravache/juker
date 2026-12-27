using System.Reflection;

namespace Juker.Host.Alerts;

/// <summary>O erro que derruba o servidor: sai no log, sem segredo, e não no texto cru que o .NET escreveria (SPEC-0008).</summary>
internal static class FatalError
{
    private static readonly Action<ILogger, Exception?> LogStopped =
        LoggerMessage.Define(LogLevel.Critical, new EventId(1, nameof(LogStopped)), "O Juker parou por causa de um erro");

    /// <summary>
    /// Se o processo é o do próprio Juker. Dentro de outro, como o dos testes ou o do <c>dotnet ef</c>, a exceção segue para quem
    /// subiu o host.
    /// </summary>
    public static bool IsOwnProcess { get; } = Assembly.GetEntryAssembly() == typeof(FatalError).Assembly;

    /// <summary>Escreve o erro no log, espera a linha sair e devolve 1, o código de saída.</summary>
    /// <param name="app">O host, que pode já ter sido descartado por quem o rodava.</param>
    /// <param name="logger">Pedido antes do erro: de um host descartado não sai outro.</param>
    /// <param name="exception">O que derrubou o servidor.</param>
    public static async Task<int> StopAsync(WebApplication app, ILogger logger, Exception exception)
    {
        LogStopped(logger, exception);

        // O console escreve em segundo plano: descartar o app é o que faz a última linha sair.
        await app.DisposeAsync().ConfigureAwait(false);
        return 1;
    }
}
