namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>Uma chave do B2. A chave mestra é a que tem o código igual ao da conta.</summary>
/// <param name="Buckets">Os baldes em que ela vale. Nulo: todos.</param>
internal sealed record B2Key(string Id, string Secret, string Name, IReadOnlyList<string> Capabilities, IReadOnlyList<string>? Buckets, string? Prefix)
{
    public bool Can(string capability) => Capabilities.Contains(capability, StringComparer.Ordinal);

    public bool Reaches(string bucketId) => Buckets is null || Buckets.Contains(bucketId, StringComparer.Ordinal);
}
