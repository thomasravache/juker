using System.Security.Cryptography;

namespace Juker.Modules.Venues.Domain;

/// <summary>A senha da equipe: sorteada pelo Juker, lida num papel e digitada no celular.</summary>
public static class StaffPassword
{
    // Sem 0, 1, i, l e o, que se confundem no papel.
    private const string Symbols = "abcdefghjkmnpqrstuvwxyz23456789";

    /// <summary>Uma senha nova, em quatro grupos de 4 símbolos separados por hífen.</summary>
    public static string Generate() =>
        string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString(Symbols, 4)));

    /// <summary>O formato em que a senha é guardada (em hash) e comparada, venha ela escrita como vier.</summary>
    public static string Normalize(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);

        return typed
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();
    }
}
