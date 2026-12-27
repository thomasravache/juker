using System.Text.Json.Nodes;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Um vídeo do <see cref="ScriptedYouTube"/>, que toca em qualquer bar se o teste não diz o contrário.</summary>
/// <param name="Id">O código de 11 caracteres.</param>
internal sealed record FakeVideo(string Id, string Title)
{
    public string Channel { get; init; } = "Canal de Fora";

    /// <summary>A duração como o YouTube a escreve, ou nulo para o vídeo vir sem ela.</summary>
    public string? Duration { get; init; } = "PT3M25S";

    public bool IsEmbeddable { get; init; } = true;

    public bool IsPrivate { get; init; }

    /// <summary>O que falta no item do <c>videos.list</c>, como <c>status</c> ou <c>snippet.title</c>; nulo se não falta nada.</summary>
    public string? Missing { get; init; }

    /// <summary>O item do <c>search.list</c>: o título dele vem com entidades HTML e por isso não serve.</summary>
    public JsonObject ToFound() => new()
    {
        ["kind"] = "youtube#searchResult",
        ["id"] = new JsonObject { ["kind"] = "youtube#video", ["videoId"] = Id },
        ["snippet"] = new JsonObject { ["title"] = $"&quot;{Title}&quot;", ["channelTitle"] = Channel, ["liveBroadcastContent"] = "none" },
    };

    /// <summary>O item do <c>videos.list</c>.</summary>
    public JsonObject ToListed()
    {
        var details = new JsonObject { ["contentRating"] = new JsonObject() };
        if (Duration is not null)
        {
            details["duration"] = Duration;
        }

        var item = new JsonObject
        {
            ["kind"] = "youtube#video",
            ["id"] = Id,
            ["snippet"] = new JsonObject { ["title"] = Title, ["channelTitle"] = Channel, ["liveBroadcastContent"] = "none" },
            ["contentDetails"] = details,
            ["status"] = new JsonObject { ["privacyStatus"] = IsPrivate ? "private" : "public", ["embeddable"] = IsEmbeddable, ["madeForKids"] = false },
        };
        if (Missing?.Split('.') is { } path)
        {
            path[..^1].Aggregate(item, (part, name) => part[name]!.AsObject()).Remove(path[^1]);
        }

        return item;
    }
}
