namespace Juker.TestKit.E2E;

/// <summary>O que o player falso faz agora, visto de dentro dele e não pelo que ele conta à página.</summary>
/// <param name="VideoId">O último vídeo carregado, ou nulo.</param>
/// <param name="State">O número do estado, como na IFrame Player API: 1 é tocando.</param>
/// <param name="Position">O ponto do vídeo, em segundos.</param>
/// <param name="Muted">Se está sem som. Nasce assim.</param>
/// <param name="Volume">De 0 a 100.</param>
internal sealed record FakePlayerState(string? VideoId, int State, double Position, bool Muted, int Volume)
{
    public bool IsPlaying => State == 1;
}
