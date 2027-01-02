using System.Globalization;
using System.Security.Cryptography;

namespace Juker.IntegrationTests.Package;

/// <summary>Uma cópia cifrada, com o nome do contrato: <c>juker-AAAA-MM-DD-HHMM-&lt;SHA-256 dos bytes&gt;.dump.age</c>.</summary>
internal sealed record BackupFile(string Name, byte[] Content, DateTimeOffset At)
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public string Hash => HashOf(Content);

    /// <summary>A cópia de tantos dias e horas atrás. Sem os bytes, são sorteados: quem busca não abre.</summary>
    public static BackupFile From(double daysAgo, byte[]? content = null)
    {
        var at = TimeProvider.System.GetUtcNow().AddDays(-daysAgo);
        content ??= RandomNumberGenerator.GetBytes(50_000);
        return new BackupFile(NameOf(TimeZoneInfo.ConvertTime(at, SaoPaulo).ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture), content), content, at);
    }

    /// <summary>O nome certo para estes bytes, com a data que o teste quiser, mesmo impossível.</summary>
    public static string NameOf(string date, byte[] content) => $"juker-{date}-{HashOf(content)}.dump.age";

    private static string HashOf(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
