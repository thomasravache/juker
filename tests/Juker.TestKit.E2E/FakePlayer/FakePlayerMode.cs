namespace Juker.TestKit.E2E;

/// <summary>Como o player falso abre (SPEC-0021, seção 6).</summary>
public enum FakePlayerMode
{
    /// <summary>Abre e toca.</summary>
    Ready,

    /// <summary>O navegador só deixa tocar depois do primeiro clique ou tecla na página que tem o player.</summary>
    SoundBlocked,

    /// <summary>O player nunca abre.</summary>
    NeverOpens,
}
