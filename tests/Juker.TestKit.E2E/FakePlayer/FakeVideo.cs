namespace Juker.TestKit.E2E;

/// <summary>O que o player falso faz com um vídeo; vai escrito no código dele (SPEC-0021, seção 6).</summary>
public enum FakeVideo
{
    /// <summary>Toca até o fim.</summary>
    Normal,

    /// <summary>O dono não deixa tocar fora do YouTube: erro 150.</summary>
    Refused,

    /// <summary>Para na metade; carregado de novo, vai até o fim.</summary>
    Stalls,

    /// <summary>Repete o fim do vídeo anterior por 1 s, já com o próprio endereço, e então toca.</summary>
    RepeatsEnd,
}
