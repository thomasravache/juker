#pragma warning disable MA0025 // Esqueleto da SPEC-0046: ReadId lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>O link que o cliente cola na tela Buscar (SPEC-0046, seção 6). O da planilha tem outra regra.</summary>
public static class YouTubeVideoLink
{
    /// <summary>O código de 11 caracteres do vídeo, ou nulo se o texto não é um link aceito. O endereço é só lido, nunca aberto.</summary>
    public static string? ReadId(string text) => throw new NotImplementedException();
}
