using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>
/// Os campos de um pedido à API: o JSON de um POST ou a linha do endereço de um GET. Campo que falta, sobra ou vem com outro tipo é
/// <c>bad_request</c>: "The request had the wrong fields or illegal values".
/// </summary>
internal sealed class B2Fields
{
    private readonly JsonObject _fields;
    private readonly bool _isQuery;

    private B2Fields(JsonObject fields, bool isQuery)
    {
        _fields = fields;
        _isQuery = isQuery;
    }

    public static B2Fields Read(HttpRequest request, byte[] body, string[] required, string[] optional)
    {
        var isQuery = HttpMethods.IsGet(request.Method);
        var fields = isQuery ? FromQuery(request.Query) : FromJson(body);
        var extra = fields.Select(field => field.Key).FirstOrDefault(name => !required.Contains(name, StringComparer.Ordinal) && !optional.Contains(name, StringComparer.Ordinal));
        if (extra is not null)
        {
            throw B2Refusal.BadRequest($"unknown field: {extra}");
        }

        var missing = required.FirstOrDefault(name => fields[name] is null);
        return missing is null ? new B2Fields(fields, isQuery) : throw B2Refusal.BadRequest($"required field {missing} is missing");
    }

    public string Text(string name) => OptionalText(name) ?? throw B2Refusal.BadRequest($"required field {name} is missing");

    public string? OptionalText(string name) => TextOf(_fields[name], name);

    public int? Number(string name) => _isQuery && _fields[name] is { } text
        ? int.TryParse(text.GetValue<string>(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : throw Wrong(name)
        : NumberOf(_fields[name], name);

    public bool? Flag(string name) => _fields[name] switch
    {
        null => null,
        JsonValue value when value.GetValueKind() is JsonValueKind.True or JsonValueKind.False => value.GetValue<bool>(),
        JsonValue value when _isQuery && bool.TryParse(value.GetValue<string>(), out var flag) => flag,
        _ => throw Wrong(name),
    };

    public JsonObject? Object(string name) => _fields[name] switch
    {
        null => null,
        JsonObject value => value,
        _ => throw Wrong(name),
    };

    public JsonArray? Array(string name) => _fields[name] switch
    {
        null => null,
        JsonArray value => value,
        _ => throw Wrong(name),
    };

    public IReadOnlyList<string>? Texts(string name) => Array(name)?.Select(each => TextOf(each, name) ?? throw Wrong(name)).ToList();

    public static string? TextOf(JsonNode? node, string name) => node switch
    {
        null => null,
        JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>(),
        _ => throw Wrong(name),
    };

    public static int? NumberOf(JsonNode? node, string name) => node switch
    {
        null => null,
        JsonValue value when value.GetValueKind() == JsonValueKind.Number && value.TryGetValue<int>(out var number) => number,
        _ => throw Wrong(name),
    };

    private static B2Refusal Wrong(string name) => B2Refusal.BadRequest($"illegal value for field {name}");

    private static JsonObject FromQuery(IQueryCollection query)
    {
        var fields = new JsonObject();
        foreach (var (name, values) in query)
        {
            fields[name] = values.Count == 1 ? values[0] : throw Wrong(name);
        }

        return fields;
    }

    private static JsonObject FromJson(byte[] body)
    {
        try
        {
            return JsonNode.Parse(body) as JsonObject ?? throw B2Refusal.BadRequest("the body is not a JSON object");
        }
        catch (JsonException problem)
        {
            throw B2Refusal.BadRequest($"the body is not valid JSON: {problem.Message}");
        }
    }
}
