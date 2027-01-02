namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>Uma versão guardada: um arquivo enviado ou a marca que esconde os de antes.</summary>
/// <param name="IsHideMarker">Se é a marca, e não um arquivo.</param>
/// <param name="UploadedAt">A hora que o B2 marcou, e não quem enviou.</param>
internal sealed record B2Version(string Id, string BucketId, string Name, bool IsHideMarker, byte[] Content, DateTimeOffset UploadedAt)
{
    public string ContentType { get; init; } = "application/octet-stream";

    /// <summary>O SHA-1 que veio no envio e que o B2 conferiu.</summary>
    public string Sha1 { get; init; } = "";

    public IReadOnlyDictionary<string, string> Info { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary><c>compliance</c>, <c>governance</c> ou nulo, sem trava.</summary>
    public string? LockMode { get; init; }

    public DateTimeOffset? LockedUntil { get; init; }

    public bool IsLockedAt(DateTimeOffset moment) => LockedUntil > moment;
}
