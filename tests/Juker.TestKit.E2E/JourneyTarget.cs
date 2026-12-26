namespace Juker.TestKit.E2E;

/// <summary>O endereço, o bar e a equipe de um pacote que já está no ar, lidos das variáveis (SPEC-0036, seção 6).</summary>
public sealed class JourneyTarget
{
    private const string BaseUrlVariable = AspireAppFixture.BaseUrlVariable;
    private const string VenueVariable = "JUKER_E2E_VENUE";
    private const string UserVariable = "JUKER_E2E_USER";
    private const string PasswordVariable = "JUKER_E2E_PASSWORD";

    private JourneyTarget(Uri address, string venue, string userName, string password)
    {
        Address = address;
        Venue = venue;
        UserName = userName;
        Password = password;
    }

    public Uri Address { get; }

    /// <summary>O slug do bar.</summary>
    public string Venue { get; }

    public string UserName { get; }

    public string Password { get; }

    /// <summary>O destino da jornada curta, ou nulo sem <c>JUKER_E2E_BASE_URL</c>: aí ela usa o AppHost.</summary>
    /// <param name="variable">O valor de uma variável de ambiente, ou nulo.</param>
    /// <exception cref="InvalidOperationException">Falta outra variável. O texto cita a primeira que faltou.</exception>
    public static JourneyTarget? Read(Func<string, string?> variable)
    {
        ArgumentNullException.ThrowIfNull(variable);

        return variable(BaseUrlVariable) is { } address && !string.IsNullOrWhiteSpace(address)
            ? new JourneyTarget(new Uri(address, UriKind.Absolute), Required(VenueVariable), Required(UserVariable), Required(PasswordVariable))
            : null;

        string Required(string name) => variable(name) is { } value && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"Falta a variável {name}.");
    }

    /// <summary>Por que uma medida do pacote não roda, ou nulo se ela roda: sem endereço não há pacote para medir.</summary>
    public static string? MeasureSkipReason(Func<string, string?> variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return string.IsNullOrWhiteSpace(variable(BaseUrlVariable)) ? $"Só roda contra o pacote ({BaseUrlVariable})." : null;
    }

    /// <summary>Se o navegador aceita o certificado interno do Caddy: só em HTTPS e com o host exatamente <c>localhost</c>.</summary>
    /// <param name="baseUrl">O valor de <c>JUKER_E2E_BASE_URL</c>, ou nulo.</param>
    public static bool AcceptsInternalCertificate(string? baseUrl) =>
        Uri.TryCreate(baseUrl, UriKind.Absolute, out var address)
        && string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
        && string.Equals(address.Host, "localhost", StringComparison.Ordinal);
}
