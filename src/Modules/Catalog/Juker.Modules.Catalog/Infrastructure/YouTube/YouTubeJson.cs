using System.Text.Json;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>Leitura das respostas da API.</summary>
internal static class YouTubeJson
{
    /// <summary>A resposta, ou nulo se o texto não é o JSON esperado.</summary>
    public static TResponse? Read<TResponse>(string json)
        where TResponse : class => Read(() => JsonSerializer.Deserialize<TResponse>(json, JsonSerializerOptions.Web));

    /// <summary>Uma parte da resposta, ou nulo se ela não tem o formato esperado.</summary>
    public static TPart? Read<TPart>(JsonElement json)
        where TPart : class => Read(() => json.Deserialize<TPart>(JsonSerializerOptions.Web));

    private static T? Read<T>(Func<T?> read)
        where T : class
    {
        try
        {
            return read();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
