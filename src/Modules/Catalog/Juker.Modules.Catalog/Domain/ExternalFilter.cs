namespace Juker.Modules.Catalog.Domain;

/// <summary>O filtro dos vídeos que vêm de uma busca fora do catálogo (SPEC-0014, seção 6).</summary>
public static class ExternalFilter
{
    /// <summary>Se o vídeo pode tocar num bar. A duração máxima e o veto são de cada bar e ficam para a leitura.</summary>
    public static bool Allows(ListedVideo video)
    {
        ArgumentNullException.ThrowIfNull(video);

        return video is
        {
            IsPrivate: false,
            IsEmbeddable: true,
            IsAgeRestricted: false,
            IsBlockedInBrazil: false,
            IsMadeForKids: false,
            IsLiveNow: false,
        }
            && video.Duration > TimeSpan.Zero;
    }
}
