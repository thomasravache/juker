#pragma warning disable MA0025, CA1822 // Esqueleto do contrato (SPEC-0020): lança NotImplementedException até a implementação
namespace Juker.TestKit.E2E;

/// <summary>Uma TV conectada que fala com o Juker por HTTP, sem página nem player (SPEC-0020).</summary>
/// <remarks>O servidor ignora fim antes de 5 s: avance o relógio com <c>AdvanceClockAsync</c> antes de mandar <c>ended</c>.</remarks>
public sealed class TestTv
{
    internal TestTv()
    {
    }

    /// <summary>Manda uma batida. Status diferente de 200 vira <see cref="HttpRequestException"/> com ele.</summary>
    public Task<TvAnswer> SyncAsync(TvBeat beat, CancellationToken cancellationToken) => throw new NotImplementedException();
}
