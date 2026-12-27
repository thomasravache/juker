using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>Os nomes e os tipos que o JavaScript da TV lê. Nenhum compilador os confere.</summary>
[Trait("Category", "Integration")]
public sealed class SyncContractTests(PostgresFixture db)
{
    private static readonly string[] TextFields = ["venue", "code", "address", "qrUrl", "version"];
    private static readonly string[] SongFields = ["requestId", "provider", "externalId", "title", "artist", "kind"];
    private static readonly string[] ReserveFields = ["provider", "externalId", "title", "artist"];

    [Fact]
    [Trait("Spec", "SPEC-0020:CT-01")]
    public async Task Resposta_tem_todos_os_campos_com_estes_nomes_e_tipos()
    {
        // Dado A tocando, com uma próxima e uma da casa na reserva
        await using var host = new PlaybackHost(db);
        host.SetHousePlaylist(host.Rock, "Da casa");
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();

        // Quando a TV manda o corpo do exemplo, então a resposta tem todos os campos
        var playing = await SyncAsync(tv, Example(ids[0]));
        ShouldHaveEveryField(playing);
        Kind(playing, "retryIn").Should().Be(JsonValueKind.Null);
        ShouldBeSong(playing.GetProperty("now"), JsonValueKind.Number);
        playing.GetProperty("now").GetProperty("requestId").GetGuid().Should().Be(ids[0]);
        var next = playing.GetProperty("next").EnumerateArray().ToList();
        next.Should().HaveCount(2).And.AllSatisfy(song =>
        {
            Kind(song, "title").Should().Be(JsonValueKind.String);
            Kind(song, "artist").Should().Be(JsonValueKind.String);
            Kind(song, "comanda").Should().Be(JsonValueKind.Number);
            Kind(song, "score").Should().Be(JsonValueKind.Number);
        });
        playing.GetProperty("reserve").EnumerateArray().ToList().Should().ContainSingle().Which.Should().Match<JsonElement>(song =>
            ReserveFields.All(name => Kind(song, name) == JsonValueKind.String));

        // Quando três falham e o freio espera, então os campos são os mesmos, com now nulo e retryIn em número
        await tv.FailAsync(ids[0]);
        await tv.FailAsync(ids[1]);
        await tv.FailAsync(ids[2]);
        var braked = await SyncAsync(tv, Example(ids[0]));
        ShouldHaveEveryField(braked);
        Kind(braked, "now").Should().Be(JsonValueKind.Null);
        braked.GetProperty("retryIn").GetInt32().Should().Be(30);

        // E a da casa vem com a comanda nula
        host.Advance(30);
        ShouldBeSong((await SyncAsync(tv, Example(ids[0]))).GetProperty("now"), JsonValueKind.Null);
    }

    [Theory]
    [InlineData(MediaKind.Clip, "clip")]
    [InlineData(MediaKind.Karaoke, "karaoke")]
    [InlineData(MediaKind.Lyric, "lyric")]
    [InlineData(MediaKind.Live, "live")]
    [InlineData(MediaKind.Other, "other")]
    [Trait("Spec", "SPEC-0020:CT-01")]
    public async Task Cada_tipo_de_video_tem_o_nome_do_contrato(MediaKind kind, string expected)
    {
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var guest = new GuestIdentity(host.Rock.Id, new DateOnly(2030, 1, 1), 12, Guid.NewGuid());
        await host.Queue.AddAsync(guest, host.AddSong("A", kind).MediaId, TestContext.Current.CancellationToken);

        (await tv.IdleAsync()).Now!.Kind.Should().Be(expected);
    }

    private static string Example(Guid playing) =>
        $$"""{ "playing": "{{playing}}", "state": "playing", "position": 63.2, "played": 41.0, "failure": null, "problem": null }""";

    private static async Task<JsonElement> SyncAsync(TvClient tv, string body)
    {
        using var response = await tv.PostAsync(body);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return document.RootElement.Clone();
    }

    private static void ShouldHaveEveryField(JsonElement reply)
    {
        TextFields.Should().AllSatisfy(name => Kind(reply, name).Should().Be(JsonValueKind.String, "{0} é texto", name));
        Kind(reply, "paused").Should().Be(JsonValueKind.False);
        Kind(reply, "accepting").Should().Be(JsonValueKind.True);
        Kind(reply, "next").Should().Be(JsonValueKind.Array);
        Kind(reply, "reserve").Should().Be(JsonValueKind.Array);
        reply.TryGetProperty("now", out _).Should().BeTrue("now vem mesmo nulo");
        reply.TryGetProperty("retryIn", out _).Should().BeTrue("retryIn vem mesmo nulo");
    }

    private static void ShouldBeSong(JsonElement song, JsonValueKind comanda)
    {
        SongFields.Should().AllSatisfy(name => Kind(song, name).Should().Be(JsonValueKind.String, "{0} é texto", name));
        Kind(song, "startAt").Should().Be(JsonValueKind.Number);
        Kind(song, "comanda").Should().Be(comanda);
    }

    // Undefined é o campo que não veio.
    private static JsonValueKind Kind(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? value.ValueKind : JsonValueKind.Undefined;
}
