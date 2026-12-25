using System.Buffers.Binary;
using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Sessions.Domain;

/// <summary>O código e o passe da TV: uma conta com o segredo do bar e o relógio (SPEC-0013, seção 6).</summary>
public static class TvPin
{
    private const int WindowSeconds = 900;
    private const int PassBytes = 16;

    /// <summary>O par que a TV mostra neste instante.</summary>
    public static VenuePin At(byte[] secret, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(secret);

        return OfWindow(secret, WindowOf(now));
    }

    /// <summary>Se o texto é o passe da janela deste instante ou o da anterior.</summary>
    public static bool AcceptsPass(byte[] secret, DateTimeOffset now, string text) => Accepts(secret, now, text, pin => pin.Pass);

    /// <summary>Se o texto é o código de 4 dígitos da janela deste instante ou o da anterior.</summary>
    public static bool AcceptsCode(byte[] secret, DateTimeOffset now, string text) => Accepts(secret, now, text, pin => pin.Code);

    private static bool Accepts(byte[] secret, DateTimeOffset now, string text, Func<VenuePin, string> part)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(text);

        var typed = Encoding.UTF8.GetBytes(text);
        var window = WindowOf(now);

        // Sempre as duas contas: a demora da resposta não diz qual das janelas acertou.
        return Matches(window) | Matches(window - 1);

        bool Matches(long candidate) =>
            CryptographicOperations.FixedTimeEquals(typed, Encoding.UTF8.GetBytes(part(OfWindow(secret, candidate))));
    }

    private static long WindowOf(DateTimeOffset now) => now.ToUnixTimeSeconds() / WindowSeconds;

    private static VenuePin OfWindow(byte[] secret, long window)
    {
        Span<byte> message = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(message, window);
        ReadOnlySpan<byte> mac = HMACSHA256.HashData(secret, message);

        var code = BinaryPrimitives.ReadUInt32BigEndian(mac[PassBytes..]) % 10_000;
        return new VenuePin(
            code.ToString("D4", CultureInfo.InvariantCulture),
            Base64Url.EncodeToString(mac[..PassBytes]),
            DateTimeOffset.FromUnixTimeSeconds((window + 1) * WindowSeconds));
    }
}
