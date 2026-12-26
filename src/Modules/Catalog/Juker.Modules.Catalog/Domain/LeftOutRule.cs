namespace Juker.Modules.Catalog.Domain;

/// <summary>A regra do que fica fora da planilha (SPEC-0016, seção 6).</summary>
public static class LeftOutRule
{
    private static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(10);

    // Menos que isso sairia "0:00" na planilha, que o import-catalog recusa.
    private static readonly TimeSpan MinDuration = TimeSpan.FromSeconds(1);

    /// <summary>O primeiro motivo que vale para o vídeo, ou nulo se ele entra.</summary>
    /// <param name="video">O vídeo, ou nulo se a fonte não o devolveu.</param>
    public static LeftOutReason? Find(ListedVideo? video) => video switch
    {
        null or { IsPrivate: true } => LeftOutReason.Private,
        { IsEmbeddable: false } or { IsAgeRestricted: true } => LeftOutReason.NotPlayableOutside,
        { IsBlockedInBrazil: true } => LeftOutReason.BlockedInBrazil,
        { IsMadeForKids: true } => LeftOutReason.MadeForKids,
        { IsLiveNow: true } or { Duration: null } => LeftOutReason.LiveNow,
        _ when video.Duration < MinDuration => LeftOutReason.LiveNow,
        _ when video.Duration > MaxDuration => LeftOutReason.TooLong,
        _ => null,
    };
}
