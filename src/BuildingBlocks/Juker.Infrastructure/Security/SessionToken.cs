#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0009): lança NotImplementedException até a implementação
namespace Juker.Infrastructure.Security;

/// <summary>Código de sessão (ADR-0022): o cookie leva o código, o banco guarda só o hash.</summary>
public static class SessionToken
{
    /// <summary>32 bytes aleatórios em base64url (43 caracteres).</summary>
    public static string Create() => throw new NotImplementedException();

    /// <summary>SHA-256 do texto em UTF-8.</summary>
    public static byte[] Hash(string token) => throw new NotImplementedException();
}
