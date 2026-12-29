using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Contracts;

/// <summary>Tentativa de entrar com uma comanda.</summary>
/// <param name="Venue">O bar da página.</param>
/// <param name="Comanda">Número digitado.</param>
/// <param name="Code">Os 4 dígitos digitados ou o passe do QR.</param>
/// <param name="DeviceId">Código aleatório do aparelho.</param>
/// <param name="Network">Chave de rede (só para o limite de tentativas; não é gravada).</param>
public sealed record EntryAttempt(VenueId Venue, int Comanda, string Code, Guid DeviceId, string Network)
{
    /// <summary>Só o nome: o código digitado e a chave de rede não podem ir para o log.</summary>
    public override string ToString() => nameof(EntryAttempt);
}
