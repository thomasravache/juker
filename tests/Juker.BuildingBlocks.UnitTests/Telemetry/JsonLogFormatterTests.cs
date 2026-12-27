using System.Text.Json;
using AwesomeAssertions;
using Juker.Infrastructure.Telemetry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>A linha de log: um objeto JSON, com os campos da seção 6 da SPEC-0008.</summary>
[Trait("Category", "Unit")]
public sealed class JsonLogFormatterTests
{
    private const string Category = "Juker.Teste";
    private const string Venue = "3f0c6f0a-3a53-4a0e-9a1f-1d2f3c4b5a69";

    private readonly JsonLogFormatter _formatter = new(
        new LogRedactor([]), new FakeTimeProvider(new DateTimeOffset(2030, 1, 2, 1, 10, 2, 118, TimeSpan.Zero)));

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-05")]
    public void Registro_completo_e_registro_so_com_a_mensagem_saem_em_duas_linhas_de_JSON()
    {
        // Dado um registro com quebra de linha, exceção, dois valores, um valor vazio e o escopo de uma requisição
        var scopes = new LoggerExternalScopeProvider();
        using var output = new StringWriter();
        using (scopes.Push(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["RequestId"] = "0HNA1:00000002",
            ["VenueId"] = Venue,
        }))
        {
            Write(
                output,
                scopes,
                LogLevel.Warning,
                "Comando \"Entrar\" falhou:\r\ncódigo inválido",
                new InvalidOperationException("primeira linha\nsegunda linha"),
                ("CommandType", "Entrar"),
                ("ErrorCode", "PIN_INVALID"),
                ("ErrorMessage", null));
        }

        // E outro, fora de requisição, só com a mensagem
        Write(output, scopes, LogLevel.Information, "Juker no ar", exception: null);

        // Então saem duas linhas, cada uma um objeto
        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(2);
        output.ToString().Should().EndWith("\n");

        // A primeira com todos os campos, sem o valor vazio
        using var full = JsonDocument.Parse(lines[0]);
        NamesOf(full.RootElement).Should().BeEquivalentTo(
            "time", "level", "category", "message", "requestId", "venueId", "data", "exception");
        TextOf(full, "time").Should().Be("2030-01-02T01:10:02.118Z");
        TextOf(full, "level").Should().Be("Warning");
        TextOf(full, "category").Should().Be(Category);
        TextOf(full, "message").Should().Be("Comando \"Entrar\" falhou:\r\ncódigo inválido");
        TextOf(full, "requestId").Should().Be("0HNA1:00000002");
        TextOf(full, "venueId").Should().Be(Venue);
        TextOf(full, "exception").Should().Contain(nameof(InvalidOperationException)).And.Contain("primeira linha\nsegunda linha");
        var data = full.RootElement.GetProperty("data");
        NamesOf(data).Should().BeEquivalentTo("CommandType", "ErrorCode");
        data.GetProperty("CommandType").GetString().Should().Be("Entrar");
        data.GetProperty("ErrorCode").GetString().Should().Be("PIN_INVALID");

        // E a segunda sem os que não têm valor
        using var simple = JsonDocument.Parse(lines[1]);
        NamesOf(simple.RootElement).Should().BeEquivalentTo("time", "level", "category", "message");
        TextOf(simple, "level").Should().Be("Information");
        TextOf(simple, "message").Should().Be("Juker no ar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-05")]
    public void Linha_passa_pelo_redator_antes_de_sair()
    {
        using var output = new StringWriter();

        Write(
            output,
            new LoggerExternalScopeProvider(),
            LogLevel.Error,
            "Pedido de 203.0.113.9 com abc-123",
            new InvalidOperationException("Conexão recusada (203.0.113.9:443)"),
            ("Address", "203.0.113.9"),
            ("Password", "abc-123"));

        using var line = JsonDocument.Parse(output.ToString());
        TextOf(line, "message").Should().Be("Pedido de [oculto] com [oculto]");
        TextOf(line, "exception").Should().Contain("Conexão recusada ([oculto]:443)");
        line.RootElement.GetProperty("data").EnumerateObject().Select(field => field.Value.GetString())
            .Should().Equal("[oculto]", "[oculto]");
    }

    // O estado é o que o ILogger entrega: os valores pelo nome e, no fim, o texto original da mensagem.
    private void Write(
        StringWriter output,
        LoggerExternalScopeProvider scopes,
        LogLevel level,
        string message,
        Exception? exception,
        params (string Name, object? Value)[] values)
    {
        List<KeyValuePair<string, object?>> state =
            [.. values.Select(value => KeyValuePair.Create(value.Name, value.Value)), KeyValuePair.Create("{OriginalFormat}", (object?)message)];
        var entry = new LogEntry<IReadOnlyList<KeyValuePair<string, object?>>>(
            level, Category, new EventId(1), state, exception, (_, _) => message);
        _formatter.Write(in entry, scopes, output);
    }

    private static IEnumerable<string> NamesOf(JsonElement element) => element.EnumerateObject().Select(field => field.Name);

    private static string? TextOf(JsonDocument line, string field) => line.RootElement.GetProperty(field).GetString();
}
