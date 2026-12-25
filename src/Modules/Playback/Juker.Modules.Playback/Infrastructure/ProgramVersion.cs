#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0020): lança NotImplementedException até a implementação
namespace Juker.Modules.Playback.Infrastructure;

/// <summary>A versão do programa, para a TV saber que ele mudou e recarregar.</summary>
public static class ProgramVersion
{
    /// <summary>16 letras do SHA-256 dos arquivos <c>Juker.*</c> da pasta: nome e conteúdo, em ordem de nome.</summary>
    public static string Of(string folder) => throw new NotImplementedException();
}
