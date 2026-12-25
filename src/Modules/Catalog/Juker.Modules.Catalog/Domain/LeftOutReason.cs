namespace Juker.Modules.Catalog.Domain;

/// <summary>Por que um vídeo fica fora da planilha, na ordem em que os motivos valem (SPEC-0016, seção 6).</summary>
public enum LeftOutReason
{
    Private,
    NotPlayableOutside,
    BlockedInBrazil,
    MadeForKids,
    LiveNow,
    TooLong,
}
