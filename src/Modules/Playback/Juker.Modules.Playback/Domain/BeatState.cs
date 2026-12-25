namespace Juker.Modules.Playback.Domain;

/// <summary>O que a TV está fazendo com o pedido que carregou.</summary>
public enum BeatState
{
    Idle,
    Loading,
    Playing,
    Paused,
    Ended,
    Failed,
}
