using Juker.Infrastructure.Security;

namespace Juker.IntegrationTests.Venues;

/// <summary>O limite de tentativas verdadeiro, que anota o tamanho da maior chave e avisa a cada reserva feita.</summary>
internal sealed class ObservedAttemptLimiter(TimeProvider time) : IAttemptLimiter
{
    private readonly AttemptLimiter _real = new(time);

    public int LongestKey { get; private set; }

    /// <summary>Roda logo depois de cada reserva aceita, com a regra dela.</summary>
    public Action<AttemptRule> OnReserved { get; set; } = _ => { };

    public bool TryReserve(AttemptRule rule, string key)
    {
        LongestKey = Math.Max(LongestKey, key.Length);
        if (!_real.TryReserve(rule, key))
        {
            return false;
        }

        OnReserved(rule);
        return true;
    }

    public void Release(AttemptRule rule, string key) => _real.Release(rule, key);
}
