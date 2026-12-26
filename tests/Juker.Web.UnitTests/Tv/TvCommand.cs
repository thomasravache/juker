using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AwesomeAssertions;

namespace Juker.Web.UnitTests.Tv;

/// <summary>Um comando que o <c>core.js</c> devolveu. Os campos que ele não usa ficam nulos.</summary>
internal sealed record TvCommand(string Do, string? VideoId = null, double? StartAt = null, TvBody? Body = null, TvView? View = null)
{
    // Campo que falta ou que sobra é erro de contrato.
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
    };

    private static readonly string[] WithoutFields = ["play", "pause", "stop", "retryPlayer", "reloadPage"];

    public bool Is(string name) => string.Equals(Do, name, StringComparison.Ordinal);

    /// <summary>Lê a lista de um passo e confere o que vale em todos: a <c>view</c> por último e nada depois de recarregar.</summary>
    public static IReadOnlyList<TvCommand> Read(string json)
    {
        if (string.Equals(json, "[]", StringComparison.Ordinal))
        {
            return [];
        }

        using var list = JsonDocument.Parse(json);
        List<TvCommand> commands = [.. list.RootElement.EnumerateArray().Select(Read)];
        commands.SkipLast(1).Select(command => command.Do).Should().NotContain(["show", "reloadPage"], "os dois só saem por último em {0}", json);
        return commands;
    }

    /// <summary>Como as linhas do tempo da spec escrevem: <c>load A 62</c>, <c>pause</c>.</summary>
    public override string ToString() => this switch
    {
        { Do: "load" } => string.Create(CultureInfo.InvariantCulture, $"load {VideoId} {StartAt}"),
        { Do: "sync" } => $"sync {Body}",
        { Do: "show" } => $"show {View}",
        _ => Do,
    };

    private static TvCommand Read(JsonElement command)
    {
        var name = command.GetProperty("do").GetString()!;
        var fields = command.EnumerateObject().Count() - 1;
        switch (name)
        {
            case "load":
                fields.Should().Be(2, "load tem videoId e startAt: {0}", command);
                return new TvCommand(name, command.GetProperty("videoId").GetString(), command.GetProperty("startAt").GetDouble());
            case "sync":
                fields.Should().Be(1, "sync só tem body: {0}", command);
                return new TvCommand(name, Body: command.GetProperty("body").Deserialize<TvBody>(Strict));
            case "show":
                fields.Should().Be(1, "show só tem view: {0}", command);
                return new TvCommand(name, View: command.GetProperty("view").Deserialize<TvView>(Strict));
            default:
                name.Should().BeOneOf(WithoutFields);
                fields.Should().Be(0, "{0} não tem campos: {1}", name, command);
                return new TvCommand(name);
        }
    }
}
