using System.Diagnostics;
using Xunit;

namespace Juker.E2ETests.Rehearsal;

/// <summary>
/// O limite de 5 min de uma jornada, conferido a cada passo. Não é o <c>Timeout</c> do xUnit, que passa para o teste seguinte sem
/// esperar a arrumação. A saída do teste mostra quando cada passo começou.
/// </summary>
internal sealed class Journey : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

    private readonly CancellationTokenSource _limit;
    private readonly long _started = Stopwatch.GetTimestamp();

    public Journey()
    {
        _limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _limit.CancelAfter(Limit);
    }

    /// <summary>Cancela no fim do limite.</summary>
    public CancellationToken Token => _limit.Token;

    /// <summary>Começa um passo, se ainda há tempo.</summary>
    public void Step(string what)
    {
        var elapsed = Stopwatch.GetElapsedTime(_started);
        Assert.False(_limit.IsCancellationRequested, $"A jornada passou de {Limit.TotalMinutes} min antes de: {what}.");
        TestContext.Current.TestOutputHelper?.WriteLine($"{elapsed:mm\\:ss} {what}");
    }

    public void Dispose() => _limit.Dispose();
}
