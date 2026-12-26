using System.Text.Json.Nodes;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Respostas do <c>videos.list</c> com um vídeo bom, mudado só no que o teste pede.</summary>
internal static class VideoJson
{
    /// <summary>A resposta com um vídeo que entra na planilha, depois da mudança.</summary>
    public static string With(params Action<JsonObject>[] changes)
    {
        var video = JsonNode.Parse(
            """
            {
              "id": "abcDEF123_-",
              "snippet": { "title": "Música", "channelTitle": "Canal", "liveBroadcastContent": "none" },
              "contentDetails": { "duration": "PT4M38S", "contentRating": {} },
              "status": { "privacyStatus": "public", "embeddable": true, "madeForKids": false }
            }
            """)!.AsObject();
        foreach (var change in changes)
        {
            change(video);
        }

        return new JsonObject { ["items"] = new JsonArray(video) }.ToJsonString();
    }

    /// <summary>Troca um campo, como <c>status.embeddable</c>; nulo tira o campo.</summary>
    /// <param name="json">O valor novo, em JSON.</param>
    public static Action<JsonObject> Set(string path, string? json) => video =>
    {
        var names = path.Split('.');
        var parent = names[..^1].Aggregate(video, (node, name) => node[name]!.AsObject());
        parent.Remove(names[^1]);
        if (json is not null)
        {
            parent[names[^1]] = JsonNode.Parse(json);
        }
    };
}
