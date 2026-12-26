namespace Juker.TestKit.E2E;

/// <summary>
/// Quanto a execução já adiantou o relógio do host (SPEC-0036). O relógio de teste vive na memória do processo do host: é esta soma que
/// diz que horas são nele e que o põe na hora depois de uma queda.
/// </summary>
internal sealed class AdvancedTime
{
    private long _ticks;

    public TimeSpan Total => TimeSpan.FromTicks(Interlocked.Read(ref _ticks));

    public void Add(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
}
