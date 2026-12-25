namespace Juker.Modules.Playback.UnitTests;

/// <summary>O que a TV conta num passo da noite gerada.</summary>
internal enum TvAction
{
    /// <summary>A página recarregou: nenhum pedido.</summary>
    Reload,

    /// <summary>Fala de um pedido que não é o atual.</summary>
    Stranger,
    Loading,
    Playing,
    Paused,
    Ended,
    Failed,

    /// <summary>Manda de novo a batida anterior, igual.</summary>
    Repeat,
}
