using System.Globalization;
using System.Net;
using CsCheck;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>Um texto de log com um dado proibido no começo, no meio ou no fim.</summary>
/// <param name="Text">O texto como seria escrito.</param>
/// <param name="Expected">O mesmo texto com <c>[oculto]</c> no lugar do dado.</param>
/// <param name="Configured">O segredo da configuração, quando o dado é ele; senão, um que não aparece no texto.</param>
internal sealed record LeakyText(string Kind, string Text, string Expected, string Configured)
{
    public const string NetworkV4 = "IPv4";
    public const string NetworkV6 = "IPv6";
    public const string Cookie = "cookie";
    public const string Session = "sessão";
    public const string Secret = "segredo da configuração";

    private const string Hidden = "[oculto]";
    private const string Absent = "segredo-que-nao-aparece";
    private const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string TokenLetters = $"{Letters}0123456789-_";
    private const string SecretLetters = $"{TokenLetters}!@#$%&*+=/?.,:;~^()[]";

    // Um pouco de tudo o que aparece no log e se parece com o que é proibido.
    private static readonly Gen<string> CleanWord = Gen.Frequency(
        (3, Gen.OneOf(
            "12:30:45", "3:00", "2030-01-02T01:10:02.118Z", "1.2.3", "127.0.0.1", "0.0.0.0", "::1", "::", "http://127.0.0.1:8080", "[::1]:8080",
            "PIN_INVALID", "4821", "comanda=12", "Bar do Rock", "Música do Zé & Cia.", "🎵", "/b/rock/fila/trecho", "300 ms;",
            "Juker.Infrastructure.Pipeline", "6c0f0c1e-8f0b-4c53-9d0e-0d5c5f0f7a01", $"{Letters[..42]}", $"{Letters[..44]}")),
        (2, Gen.String[OneLetterOf("abcdefghijklmnopqrstuvwxyzáéçãõ"), 1, 30]));

    private static readonly Gen<string> V4 = Gen.Frequency(
        (1, Gen.OneOf("255.255.255.255", "0.0.0.1", "127.0.0.2", "10.0.0.1", "1.1.1.1")),
        (4, Gen.Byte.Array[4].Select(parts => string.Join('.', parts))))
        .Where(IsForbidden);

    // Com zeros à esquerda ou sem, com letra maiúscula ou não, com :: em qualquer lugar ou sem, e com um IPv4 no fim ou não.
    private static readonly Gen<string> V6 = (
        from groups in Gen.UShort.Array[8]
        from first in Gen.Int[0, 7]
        from zeros in Gen.Frequency((1, Gen.Const(0)), (3, Gen.Int[1, 8]))
        from padded in Gen.Bool
        from upper in Gen.Bool
        from endsInV4 in Gen.Frequency((3, Gen.Const(false)), (1, Gen.Const(true)))
        select WriteV6(groups, first, Math.Min(zeros, 8 - first), padded, upper, endsInV4))
        .Where(IsForbidden);

    private static readonly Gen<string> LongSecret = Gen.Frequency(
        (3, Gen.String[OneLetterOf(SecretLetters), 12, 80]),
        (1, Gen.Select(V4, Gen.String[OneLetterOf(TokenLetters), 12, 30], (host, path) => $"https://{host}/avisos/{path}?token={path}")));

    private static readonly Gen<(string Kind, string Leak, string Shown, string Configured, string[] After)> Leak = Gen.OneOf(
        V4.Select(address => (NetworkV4, address, Hidden, Absent, new[] { "", " ", ")", "\"", "\n", ",", ";", ".", "/", "]", ":443" })),
        V6.Select(address => (NetworkV6, address, Hidden, Absent, new[] { "", " ", ")", "\"", "\n", ",", ";", ".", "/", "]", "]:443" })),
        Gen.Select(
            Gen.OneOf("juker-cliente", "__Host-juker-cliente", "__Host-juker-equipe", "juker-tv", "__Host-juker-aparelho"),
            Gen.String[OneLetterOf(TokenLetters), 12, 80],
            (name, value) => (Cookie, $"{name}={value}", $"{name}={Hidden}", Absent, new[] { "", " ", "\n", "; outro=1" })),
        Gen.String[OneLetterOf(TokenLetters), 43, 43]
            .Select(session => (Session, session, Hidden, Absent, new[] { "", " ", ")", "\"", "\n", ",", ";", ".", "/", "]" })),
        LongSecret.Select(secret => (Secret, secret, Hidden, secret, new[] { "", " ", ")", "\"", "\n", "x", "9" })));

    /// <summary>Texto sem nada proibido.</summary>
    public static Gen<string> Clean { get; } =
        from words in CleanWord.Array[0, 8]
        from separator in Gen.OneOf(" ", "\n", ", ", " | ", "\" \"")
        select string.Join(separator, words);

    public static Gen<LeakyText> Any { get; } =
        from start in Clean
        from before in Gen.OneOf("", "(", "\"", "[", "'", "de ", "ip=")
        from leak in Leak
        from after in Gen.Int[0, leak.After.Length - 1].Select(index => leak.After[index])
        from end in Clean
        let head = start.Length == 0 ? before : $"{start} {before}"
        let tail = end.Length == 0 ? after : $"{after} {end}"
        select new LeakyText(leak.Kind, $"{head}{leak.Leak}{tail}", $"{head}{leak.Shown}{tail}", leak.Configured);

    private static Gen<char> OneLetterOf(string letters) => Gen.Int[0, letters.Length - 1].Select(index => letters[index]);

    private static bool IsForbidden(string address)
    {
        var parsed = IPAddress.Parse(address);
        var plain = parsed.IsIPv4MappedToIPv6 ? parsed.MapToIPv4() : parsed;
        return !plain.Equals(IPAddress.Loopback) && !plain.Equals(IPAddress.Any)
            && !plain.Equals(IPAddress.IPv6Loopback) && !plain.Equals(IPAddress.IPv6Any);
    }

    private static string WriteV6(ushort[] groups, int first, int zeros, bool padded, bool upper, bool endsInV4)
    {
        // O IPv4 ocupa os dois últimos grupos, e o :: não pode passar por cima dele.
        var count = endsInV4 ? 6 : 8;
        var from = Math.Min(first, count);
        var to = Math.Min(first + zeros, count);
        var format = (padded, upper) switch { (true, true) => "X4", (true, false) => "x4", (false, true) => "X", _ => "x" };
        List<string> written = [.. groups.Take(count).Select(group => group.ToString(format, CultureInfo.InvariantCulture))];
        if (endsInV4)
        {
            written.Add($"{groups[6] >> 8}.{groups[6] & 255}.{groups[7] >> 8}.{groups[7] & 255}");
        }

        return from == to
            ? string.Join(':', written)
            : $"{string.Join(':', written.Take(from))}::{string.Join(':', written.Skip(to))}";
    }
}
