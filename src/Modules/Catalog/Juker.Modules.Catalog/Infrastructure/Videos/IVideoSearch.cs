namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>Procura vídeos por texto na fonte de vídeos (ADR-0007).</summary>
internal interface IVideoSearch
{
    /// <summary>Se há chave. Sem ela, nenhuma busca pode sair.</summary>
    bool IsConfigured { get; }

    /// <summary>Procura e lê os dados do que achou, em no máximo 5 s. Cada busca enviada gasta da cota.</summary>
    /// <param name="text">O texto como a pessoa digitou.</param>
    /// <param name="mayRetry">Perguntado antes de a busca ser enviada de novo: falso desiste dela.</param>
    Task<VideoSearchAnswer> SearchAsync(string text, Func<Task<bool>> mayRetry, CancellationToken ct);
}
