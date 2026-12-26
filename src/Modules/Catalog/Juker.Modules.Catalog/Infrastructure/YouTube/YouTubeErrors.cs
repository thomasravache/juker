using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>O que pode dar errado ao falar com o YouTube, com o texto que a pessoa lê (SPEC-0016, seção 6).</summary>
internal static class YouTubeErrors
{
    public static readonly Error KeyMissing =
        new("YOUTUBE_KEY_MISSING", "Falta a chave do YouTube (YouTube:ApiKey).", ErrorType.Unavailable);

    public static readonly Error KeyRefused = new(
        "YOUTUBE_KEY_REFUSED",
        "O YouTube recusou a chave (YouTube:ApiKey). Confira se ela está certa e ativa.",
        ErrorType.Unavailable);

    public static readonly Error QuotaExceeded =
        new("YOUTUBE_QUOTA_EXCEEDED", "A cota de hoje do YouTube acabou. Tente amanhã.", ErrorType.Unavailable);

    public static readonly Error ListNotFound =
        new("YOUTUBE_LIST_NOT_FOUND", "Não achei essa playlist ou canal.", ErrorType.NotFound);

    public static readonly Error NoAnswer =
        new("YOUTUBE_NO_ANSWER", "O YouTube não respondeu. Tente de novo.", ErrorType.Unavailable);
}
