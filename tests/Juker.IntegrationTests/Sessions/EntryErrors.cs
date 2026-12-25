using Juker.SharedKernel;

namespace Juker.IntegrationTests.Sessions;

/// <summary>As quatro recusas da entrada do cliente (SPEC-0013, seção 6).</summary>
internal static class EntryErrors
{
    public static readonly Error ComandaOutOfRange =
        new("COMANDA_OUT_OF_RANGE", "Comanda inválida. Confira o número na sua comanda.", ErrorType.Validation);

    public static readonly Error TooManyAttempts = new(
        "TOO_MANY_ATTEMPTS",
        "Muitas tentativas. Tente de novo em alguns minutos ou leia o QR Code da TV.",
        ErrorType.TooManyRequests);

    public static readonly Error PinInvalid = new(
        "PIN_INVALID", "Código inválido ou vencido. Confira o código na TV ou peça à equipe do bar.", ErrorType.Unauthorized);

    /// <param name="last">A última comanda aceita deste aparelho.</param>
    public static Error DeviceComandaLimit(int last) => new(
        "DEVICE_COMANDA_LIMIT",
        $"Este aparelho já trocou de comanda hoje. Entre com a comanda {last} ou peça pelo celular de outra pessoa.",
        ErrorType.BusinessRule);
}
