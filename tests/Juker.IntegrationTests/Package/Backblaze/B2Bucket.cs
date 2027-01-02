namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>Um balde, como está agora.</summary>
internal sealed record B2Bucket(string Id, string Name, string Type)
{
    /// <summary>Se os arquivos dele podem ser travados.</summary>
    public bool HasFileLock { get; init; }

    public B2Retention? Retention { get; init; }

    public IReadOnlyList<B2LifecycleRule> Rules { get; init; } = [];

    /// <summary>Os pares de texto que quem criou o balde guardou nele, em JSON.</summary>
    public string Info { get; init; } = "{}";

    public int Revision { get; init; } = 1;
}
