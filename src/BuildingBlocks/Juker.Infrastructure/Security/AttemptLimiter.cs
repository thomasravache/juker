#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0009): lança NotImplementedException até a implementação
namespace Juker.Infrastructure.Security;

/// <summary>O <see cref="IAttemptLimiter"/> do host, com janela deslizante no relógio do <see cref="TimeProvider"/>.</summary>
public sealed class AttemptLimiter : IAttemptLimiter
{
    public AttemptLimiter(TimeProvider time) => ArgumentNullException.ThrowIfNull(time);

    public bool TryReserve(AttemptRule rule, string key) => throw new NotImplementedException();

    public void Release(AttemptRule rule, string key) => throw new NotImplementedException();
}
