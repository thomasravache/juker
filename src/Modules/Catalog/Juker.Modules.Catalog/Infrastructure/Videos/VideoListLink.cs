#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0016): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>O texto de <c>--source</c>: link de playlist, link de canal ou <c>@nome</c> (SPEC-0016, seção 6).</summary>
public static class VideoListLink
{
    /// <summary>A lista que o texto aponta, ou nulo se ele não serve. O endereço é só lido, nunca aberto.</summary>
    public static VideoList? Read(string text) => throw new NotImplementedException();
}
