using System.Net;
using System.Text.RegularExpressions;

namespace Juker.Infrastructure.Telemetry;

/// <summary>Troca por <see cref="Hidden"/> o que é segredo ou endereço de rede (SPEC-0008).</summary>
public sealed partial class LogRedactor
{
    public const string Hidden = "[oculto]";

    private const int MinSecretLength = 12;
    private const int PassLength = 22;
    private const int PinLength = 4;

    // Só contra defeito: nenhuma repetição sem limite daqui tem outra dentro, então o tempo cresce junto com o texto.
    private const int TimeoutMilliseconds = 1_000;

    private const RegexOptions Options =
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant;

    // De 0 a 255, com ou sem zeros à esquerda.
    private const string Octet = "(25[0-5]|2[0-4][0-9]|[01]?[0-9]{1,2})";
    private const string V4 = $@"({Octet}\.{Octet}\.{Octet}\.{Octet})";
    private const string Group = "[0-9A-Fa-f]{1,4}";

    private static readonly string[] SecretNames =
        ["password", "senha", "token", "cookie", "authorization", "secret", "apikey", "passe", "network", "webhook"];

    private static readonly string[] CodeNames = ["code", "codigo", "pin"];

    private static readonly IPAddress[] LocalAddresses = [IPAddress.Loopback, IPAddress.Any, IPAddress.IPv6Loopback, IPAddress.IPv6Any];

    private readonly string[] _secrets;

    /// <param name="secrets">Os segredos da configuração. Os de menos de 12 letras não contam.</param>
    public LogRedactor(IEnumerable<string> secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        _secrets = LongestFirst(secrets.Where(secret => secret.Length >= MinSecretLength));
    }

    /// <summary>A mesma linha, com os mesmos campos na mesma ordem, sem os segredos.</summary>
    public LogLine Redact(LogLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        var values = line.Data.Where(IsSecret).Select(field => field.Value).Where(value => !string.IsNullOrWhiteSpace(value)).ToList();
        var secrets = values.Count == 0 ? _secrets : LongestFirst(values.Concat(_secrets));
        try
        {
            return new LogLine(
                Clean(line.Message, secrets),
                [.. line.Data.Select(field => KeyValuePair.Create(field.Key, IsSecret(field) ? Hidden : Clean(field.Value, secrets)))],
                line.Exception is { } exception ? Clean(exception, secrets) : null);
        }
        catch (RegexMatchTimeoutException)
        {
            // Sem saber o que há no texto, ele não sai.
            return new LogLine(
                Hidden,
                [.. line.Data.Select(field => KeyValuePair.Create(field.Key, Hidden))],
                line.Exception is null ? null : Hidden);
        }
    }

    // O maior primeiro: um segredo dentro de outro, trocado antes, deixaria à mostra o resto do maior.
    private static string[] LongestFirst(IEnumerable<string> secrets) => [.. secrets.OrderByDescending(secret => secret.Length)];

    private static bool IsSecret(KeyValuePair<string, string> field) =>
        SecretNames.Any(name => field.Key.Contains(name, StringComparison.OrdinalIgnoreCase))
        || (CodeNames.Contains(field.Key, StringComparer.OrdinalIgnoreCase) && IsCode(field.Value));

    private static bool IsCode(string value) =>
        (value.Length == PinLength && value.All(char.IsAsciiDigit))
        || (value.Length == PassLength && value.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_'));

    private static string Clean(string text, string[] secrets)
    {
        foreach (var secret in secrets)
        {
            text = text.Replace(secret, Hidden, StringComparison.Ordinal);
        }

        text = CookieValue().Replace(text, $"${{name}}{Hidden}");
        text = ParameterValue().Replace(text, $"${{name}}{Hidden}");
        text = SessionCode().Replace(text, Hidden);
        text = V6Address().Replace(text, HideUnlessLocal);
        return V4Address().Replace(text, HideUnlessLocal);
    }

    private static string HideUnlessLocal(Match match) => IsLocal(match.Value) ? match.Value : Hidden;

    private static bool IsLocal(string text) =>
        IPAddress.TryParse(text, out var address)
        && LocalAddresses.Contains(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);

    [GeneratedRegex("""(?<name>juker-[0-9A-Za-z_-]{0,40}=)"?[^\s;,"]+""", Options | RegexOptions.IgnoreCase, TimeoutMilliseconds)]
    private static partial Regex CookieValue();

    [GeneratedRegex(
        """(?<name>(?<![0-9A-Za-z])(key|token|k|codigo|senha)=)"?[^\s&"]+""", Options | RegexOptions.IgnoreCase, TimeoutMilliseconds)]
    private static partial Regex ParameterValue();

    [GeneratedRegex("(?<![0-9A-Za-z_-])[0-9A-Za-z_-]{43}(?![0-9A-Za-z_-])", Options, TimeoutMilliseconds)]
    private static partial Regex SessionCode();

    // Quatro números ou mais: com cinco não é endereço, mas pode ser um com outro número colado.
    [GeneratedRegex($$"""(?<![0-9]){{Octet}}(\.{{Octet}}){3,}(?![0-9])""", Options, TimeoutMilliseconds)]
    private static partial Regex V4Address();

    // Uma linha para cada quantidade de grupos antes do ::, a primeira sem ele. O IPv4 do fim vem antes dos grupos, que
    // parariam no primeiro número dele. O % é a placa de rede, que acompanha o endereço local.
    [GeneratedRegex(
        $$"""
        (?<![0-9A-Za-z])(
          ({{Group}}:){6}{{V4}} | ({{Group}}:){7}{{Group}}
          | ({{Group}}:){7}:
          | ({{Group}}:){6}:({{Group}})?
          | ({{Group}}:){5}:({{V4}} | {{Group}}(:{{Group}}){0,1})?
          | ({{Group}}:){4}:(({{Group}}:){0,1}{{V4}} | {{Group}}(:{{Group}}){0,2})?
          | ({{Group}}:){3}:(({{Group}}:){0,2}{{V4}} | {{Group}}(:{{Group}}){0,3})?
          | ({{Group}}:){2}:(({{Group}}:){0,3}{{V4}} | {{Group}}(:{{Group}}){0,4})?
          | {{Group}}::(({{Group}}:){0,4}{{V4}} | {{Group}}(:{{Group}}){0,5})?
          | ::(({{Group}}:){0,5}{{V4}} | {{Group}}(:{{Group}}){0,6})?
        )(%[0-9A-Za-z_-]+)?(?![0-9A-Za-z])
        """,
        Options,
        TimeoutMilliseconds)]
    private static partial Regex V6Address();
}
