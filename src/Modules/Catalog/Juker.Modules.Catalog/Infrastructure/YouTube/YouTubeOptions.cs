namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>A seção <c>YouTube</c> da configuração (SPEC-0016, seção 6).</summary>
public sealed class YouTubeOptions
{
    /// <summary>A chave da API. Em branco é o mesmo que sem chave.</summary>
    public string? ApiKey { get; set; }

    /// <summary>O endereço da API, com a barra no fim.</summary>
    public Uri? BaseUrl { get; set; }
}
