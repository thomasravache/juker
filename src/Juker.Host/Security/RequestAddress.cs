namespace Juker.Host.Security;

/// <summary>Se a requisição é do endereço de desenvolvimento, em que o Juker funciona sem HTTPS.</summary>
internal static class RequestAddress
{
    public static bool IsLocalhost(this HttpRequest request) =>
        string.Equals(request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase);
}
