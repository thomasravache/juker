using Juker.Modules.Catalog.Domain;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>Pergunta à fonte de vídeos como estão os que o catálogo já tem (ADR-0007).</summary>
internal interface IVideoCheck
{
    /// <summary>O que falta configurar para a fonte responder, ou nulo.</summary>
    Error? SetupError { get; }

    /// <summary>A falha de quando a fonte não respondeu nada que servisse.</summary>
    Error NoAnswer { get; }

    /// <summary>Os vídeos que a fonte ainda tem: numa resposta que serve, o que não veio foi removido.</summary>
    /// <param name="codes">Até 50 códigos, numa chamada só.</param>
    Task<Result<CheckAnswer>> ReadAsync(IEnumerable<string> codes, CancellationToken ct);
}
