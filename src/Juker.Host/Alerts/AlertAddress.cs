namespace Juker.Host.Alerts;

/// <summary>O <c>Alerts:WebhookUrl</c>, que é segredo: quem o recusa diz o motivo, nunca o valor (SPEC-0008).</summary>
/// <param name="Value">O endereço, ou nulo se falta ou não vale.</param>
/// <param name="Error">Por que não há endereço; nulo quando há.</param>
/// <param name="IsMissing">Se a configuração está vazia, que é o jeito de desligar os avisos.</param>
internal sealed record AlertAddress(Uri? Value, string? Error, bool IsMissing)
{
    public static AlertAddress Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new AlertAddress(null, "Falta o endereço dos avisos (Alerts:WebhookUrl).", IsMissing: true);
        }

        return Uri.TryCreate(text, UriKind.Absolute, out var address) && IsAllowed(address)
            ? new AlertAddress(address, null, IsMissing: false)
            : new AlertAddress(null, "A configuração Alerts:WebhookUrl precisa ser um endereço https://.", IsMissing: false);
    }

    /// <summary>Só o nome: o endereço não pode ir para o log.</summary>
    public override string ToString() => nameof(AlertAddress);

    // Sem HTTPS, só dentro desta máquina: fora dela o endereço passaria aberto pela rede.
    private static bool IsAllowed(Uri address) =>
        string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
        || (string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal) && address.Host is "localhost" or "127.0.0.1");
}
