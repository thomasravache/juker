namespace Juker.Modules.Sessions.Contracts;

/// <summary>O código da TV em vigor.</summary>
/// <param name="Code">4 dígitos, para digitar.</param>
/// <param name="Pass">Passe longo, para o QR.</param>
/// <param name="ExpiresAt">Quando a TV passa a mostrar o próximo.</param>
public sealed record VenuePin(string Code, string Pass, DateTimeOffset ExpiresAt)
{
    /// <summary>Só o nome: o código e o passe da TV não podem ir para o log.</summary>
    public override string ToString() => nameof(VenuePin);
}
