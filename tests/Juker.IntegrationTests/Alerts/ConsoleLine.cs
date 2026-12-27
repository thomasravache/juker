using System.Text.Json.Nodes;
using AwesomeAssertions;

namespace Juker.IntegrationTests.Alerts;

/// <summary>Uma linha do console, lida como o objeto JSON que ela tem de ser.</summary>
internal sealed class ConsoleLine
{
    private readonly JsonObject _json;

    private ConsoleLine(JsonObject json) => _json = json;

    public string? Level => TextOf("level");

    public string Category => TextOf("category") ?? "";

    public string Message => TextOf("message") ?? "";

    public string? Exception => TextOf("exception");

    public string? RequestId => TextOf("requestId");

    public string? VenueId => TextOf("venueId");

    /// <summary>Os valores da mensagem, pelo nome.</summary>
    public IReadOnlyDictionary<string, string> Data => (_json["data"] as JsonObject ?? [])
        .ToDictionary(entry => entry.Key, entry => entry.Value?.ToString() ?? "", StringComparer.Ordinal);

    /// <summary>Todos os textos da linha, já sem o escape do JSON, que esconderia um segredo de quem procura.</summary>
    public IEnumerable<string> Texts => TextsIn(_json);

    public static ConsoleLine Read(string line)
    {
        line.Should().StartWith("{", "cada linha do console é um objeto JSON");
        return new ConsoleLine(JsonNode.Parse(line)!.AsObject());
    }

    /// <summary>A mesma linha com este texto na mensagem, num valor ou na exceção, como se ele tivesse vazado.</summary>
    public ConsoleLine Leaking(string field, string secret)
    {
        var copy = _json.DeepClone().AsObject();
        if (string.Equals(field, "data", StringComparison.Ordinal))
        {
            copy["data"] = new JsonObject { ["Vazou"] = secret };
        }
        else
        {
            copy[field] = $"vazou {secret} aqui";
        }

        return Read(copy.ToJsonString());
    }

    public override string ToString() => _json.ToJsonString();

    private static IEnumerable<string> TextsIn(JsonNode? node) => node switch
    {
        JsonObject fields => fields.SelectMany(entry => TextsIn(entry.Value).Append(entry.Key)),
        JsonArray items => items.SelectMany(TextsIn),
        null => [],
        _ => [node.ToString()],
    };

    private string? TextOf(string field) => _json[field]?.ToString();
}
