namespace Juker.Infrastructure.Security;

/// <summary>Limite de tentativas na memória do servidor, um só para o host.</summary>
public interface IAttemptLimiter
{
    /// <summary>Confere e conta numa operação só. Recusa não conta.</summary>
    bool TryReserve(AttemptRule rule, string key);

    /// <summary>Devolve a reserva mais nova da chave. Sem reserva, não faz nada.</summary>
    void Release(AttemptRule rule, string key);
}
