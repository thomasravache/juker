using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Juker.Infrastructure.Security;

/// <summary>Código de sessão (ADR-0022): o cookie leva o código, o banco guarda só o hash.</summary>
public static class SessionToken
{
    private const int Size = 32;

    /// <summary>32 bytes aleatórios em base64url (43 caracteres).</summary>
    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Size));

    /// <summary>SHA-256 do texto em UTF-8.</summary>
    public static byte[] Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return SHA256.HashData(Encoding.UTF8.GetBytes(token));
    }
}
