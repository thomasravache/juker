using System.Buffers;
using System.Net;

namespace Juker.Host.Security;

/// <summary>A configuração da segurança, conferida antes de o host subir (SPEC-0009, seção 6).</summary>
/// <param name="PublicUrl">O endereço do site como o navegador o manda no <c>Origin</c>, ou nulo sem a chave.</param>
/// <param name="TrustedProxies">As redes de onde vem o proxy. Vazia: ninguém informa o endereço de quem chama.</param>
internal sealed record SecuritySettings(string? PublicUrl, IReadOnlyList<IPNetwork> TrustedProxies)
{
    private const string PublicUrlKey = "Juker:PublicUrl";
    private const string TrustedProxiesKey = "Juker:TrustedProxies";
    private const string Https = "https://";

    private static readonly SearchValues<char> NotInHost = SearchValues.Create("/\\?#@ ");

    public static SecuritySettings Read(IConfiguration configuration, IHostEnvironment environment)
    {
        var publicUrl = configuration[PublicUrlKey];
        if (string.IsNullOrWhiteSpace(publicUrl))
        {
            publicUrl = environment.IsProduction()
                ? throw new InvalidOperationException($"Falta a configuração {PublicUrlKey}.")
                : null;
        }

        return new SecuritySettings(
            publicUrl is null ? null : ParsePublicUrl(publicUrl),
            [.. (configuration[TrustedProxiesKey] ?? string.Empty)
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(ParseNetwork)]);
    }

    // Só o host e a porta depois do https://. O texto é conferido antes, porque o Uri acrescenta a barra que falta.
    private static string ParsePublicUrl(string text)
    {
        if (!text.StartsWith(Https, StringComparison.OrdinalIgnoreCase)
            || text.AsSpan(Https.Length).ContainsAny(NotInHost)
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException(
                $"A configuração {PublicUrlKey} precisa ser um endereço https:// sem caminho nem barra no fim.");
        }

        // Como no navegador: letra minúscula, acento em punycode e sem a porta 443.
        return new UriBuilder(Uri.UriSchemeHttps, uri.IdnHost, uri.IsDefaultPort ? -1 : uri.Port).Uri.GetLeftPart(UriPartial.Authority);
    }

    private static IPNetwork ParseNetwork(string text) => IPNetwork.TryParse(text, out var network)
        ? network
        : throw new InvalidOperationException($"A configuração {TrustedProxiesKey} tem uma rede inválida: {text}.");
}
