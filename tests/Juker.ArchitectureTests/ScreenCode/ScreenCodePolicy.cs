#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0007): lança NotImplementedException até a implementação
namespace Juker.ArchitectureTests.ScreenCode;

/// <summary>
/// As regras de texto das telas (SPEC-0007, seção 6): o que não funciona ou não é seguro numa página desenhada no
/// servidor, nos <c>.razor</c> de <c>src/</c> e nos <c>.razor</c>, <c>.cs</c>, <c>.js</c> e <c>.css</c> de <c>src/Web/</c>.
/// </summary>
public static class ScreenCodePolicy
{
    /// <summary>Varre a pasta <c>src/</c> de <paramref name="root"/>, que é a raiz do repositório ou a de um exemplo.</summary>
    public static IReadOnlyList<ScreenCodeViolation> Scan(string root) => throw new NotImplementedException();
}
