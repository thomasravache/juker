using System.Text.Json;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>Leitura das respostas da API.</summary>
internal static class YouTubeJson
{
    /// <summary>A resposta, ou nulo se o texto não é o JSON esperado.</summary>
    public static TResponse? Read<TResponse>(string json)
        where TResponse : class
    {
        try
        {
            return JsonSerializer.Deserialize<TResponse>(json, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
