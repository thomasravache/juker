using Juker.SharedKernel;
using Microsoft.Net.Http.Headers;

namespace Juker.TestKit.Access;

/// <summary>Faz o cliente HTTP do teste agir como cliente do bar, equipe, TV ou página de outro site (SPEC-0009).</summary>
public static class AccessClientExtensions
{
    private const string SecFetchSite = "Sec-Fetch-Site";

    /// <summary>
    /// Manda o código de sessão no cookie da política, com o nome que ele tem no endereço do cliente. Repetir a mesma
    /// política troca o código.
    /// </summary>
    public static HttpClient UseSession(this HttpClient client, string policy, string token)
    {
        ArgumentNullException.ThrowIfNull(client);
        var name = CookieName(policy, client.BaseAddress);
        var others = client.DefaultRequestHeaders.TryGetValues(HeaderNames.Cookie, out var values)
            ? values.SelectMany(value => value.Split("; ")).Where(pair => !pair.StartsWith($"{name}=", StringComparison.Ordinal))
            : [];
        SetHeader(client, HeaderNames.Cookie, string.Join("; ", others.Append($"{name}={token}")));
        return client;
    }

    /// <summary>Manda os cabeçalhos com que o navegador diz de que site veio o pedido. Nulo tira o cabeçalho.</summary>
    public static HttpClient FromSite(this HttpClient client, string? secFetchSite, string? origin)
    {
        ArgumentNullException.ThrowIfNull(client);
        SetHeader(client, SecFetchSite, secFetchSite);
        SetHeader(client, HeaderNames.Origin, origin);
        return client;
    }

    private static string CookieName(string policy, Uri? address)
    {
        var name = policy switch
        {
            AccessPolicies.Guest => "juker-cliente",
            AccessPolicies.Staff => "juker-equipe",
            AccessPolicies.Tv => "juker-tv",
            _ => throw new ArgumentException($"{policy} não é uma política de AccessPolicies.", nameof(policy)),
        };
        return string.Equals(address?.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) ? $"__Host-{name}" : name;
    }

    private static void SetHeader(HttpClient client, string name, string? value)
    {
        client.DefaultRequestHeaders.Remove(name);
        if (value is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation(name, value);
        }
    }
}
