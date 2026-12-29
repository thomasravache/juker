namespace Juker.IntegrationTests.Package;

/// <summary>Como o <see cref="FakeServer"/> atende o <c>ssh</c>.</summary>
internal enum ConnectionMode
{
    Normal,

    /// <summary>O servidor não responde: o <c>ssh</c> sai com 255.</summary>
    Refused,

    /// <summary>Só metade da imagem ou da cópia passa, e o resto funciona.</summary>
    Cut,

    /// <summary>Só metade do que é mandado ao servidor passa, a começar pelos arquivos do pacote.</summary>
    CutFiles,
}
