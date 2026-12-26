using System.Net;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Harness;

/// <summary>O <see cref="TestTv"/> e os atalhos dele contra um servidor local, sem subir o AppHost.</summary>
[Trait("Category", "Integration")]
public sealed class TestTvTests
{
    private const string Token = "codigo-da-tv-do-teste";
    private const string RequestId = "7d0c0000-0000-4000-8000-000000000012";

    private const string ConnectedAnswer = $$"""{ "token": "{{Token}}" }""";
    private const string RequestedAnswer = $$"""{ "requestId": "{{RequestId}}" }""";

    private const string PlayingAnswer =
        $$"""
        { "venue": "Bar do Rock",
          "now": { "requestId": "{{RequestId}}", "provider": "youtube", "externalId": "dQw4w9WgXcQ", "title": "Evidências",
                   "artist": "Chitãozinho & Xororó", "kind": "clip", "comanda": 12, "startAt": 62.4 },
          "next": [ { "title": "Tempo Perdido", "artist": "Legião Urbana", "comanda": 7 } ],
          "paused": false, "accepting": true, "retryIn": null,
          "code": "4821", "address": "juker.exemplo/b/rock", "qrUrl": "/api/v1/tv/qr.svg?v=9f2c01ab",
          "reserve": [ { "provider": "youtube", "externalId": "M7lc1UVf-VE", "title": "Anna Júlia", "artist": "Los Hermanos" } ],
          "version": "3b1f0c77a2d94e10" }
        """;

    private const string BrakedAnswer =
        """
        { "venue": "Bar do Rock", "now": null, "next": [], "paused": true, "accepting": false, "retryIn": 30,
          "code": "4821", "address": "juker.exemplo/b/rock", "qrUrl": "/api/v1/tv/qr.svg?v=9f2c01ab", "reserve": [],
          "version": "3b1f0c77a2d94e10" }
        """;

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-09")]
    public async Task Caminhos_corpos_cookie_e_respostas_sao_os_do_contrato()
    {
        // Dado um servidor que anota os pedidos e devolve as respostas da seção 6
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await ScriptedServer.StartAsync(
            [(200, ConnectedAnswer), (200, RequestedAnswer), (200, PlayingAnswer), (200, BrakedAnswer)], cancellationToken);

        // Quando o teste conecta a TV, pede uma música e manda duas batidas, a segunda só com os valores padrão
        var tv = await server.Control.ConnectTvAsync("rock", cancellationToken);
        var requestId = await server.Control.AddRequestAsync("rock", 12, "Evidências", cancellationToken);
        var playing = await tv.SyncAsync(new TvBeat(requestId, "failed", 63.2, 41.5, "stalled", "soundBlocked"), cancellationToken);
        var braked = await tv.SyncAsync(new TvBeat(), cancellationToken);

        // Então os caminhos, os corpos e o cookie são os do contrato
        requestId.Should().Be(Guid.Parse(RequestId));
        server.Requests.Select(request => request.Line).Should().Equal(
            "POST /_test/tv", "POST /_test/requests", "POST /api/v1/tv/sync", "POST /api/v1/tv/sync");
        ShouldBeJson(server.Requests[0].Body, """{ "slug": "rock" }""");
        ShouldBeJson(server.Requests[1].Body, """{ "slug": "rock", "comanda": 12, "title": "Evidências" }""");
        ShouldBeJson(
            server.Requests[2].Body,
            $$"""{ "playing": "{{RequestId}}", "state": "failed", "position": 63.2, "played": 41.5, "failure": "stalled", "problem": "soundBlocked" }""");
        ShouldBeJson(
            server.Requests[3].Body,
            """{ "playing": null, "state": "idle", "position": 0, "played": 0, "failure": null, "problem": null }""");
        server.Requests.Skip(2).Select(request => request.Cookie).Should().AllBe($"juker-tv={Token}");

        // E a resposta traz todos os valores
        playing.Should().BeEquivalentTo(new TvAnswer
        {
            Venue = "Bar do Rock",
            Now = new TvSong(requestId, "youtube", "dQw4w9WgXcQ", "Evidências", "Chitãozinho & Xororó", "clip", 12, 62.4),
            Next = [new TvNextSong("Tempo Perdido", "Legião Urbana", 7)],
            Paused = false,
            Accepting = true,
            RetryIn = null,
            Code = "4821",
            Address = "juker.exemplo/b/rock",
            QrUrl = "/api/v1/tv/qr.svg?v=9f2c01ab",
            Reserve = [new TvReserveSong("youtube", "M7lc1UVf-VE", "Anna Júlia", "Los Hermanos")],
            Version = "3b1f0c77a2d94e10",
        });
        braked.Now.Should().BeNull();
        braked.RetryIn.Should().Be(30);
        (braked.Paused, braked.Accepting, braked.Next.Count, braked.Reserve.Count).Should().Be((true, false, 0, 0));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NoContent)]
    [Trait("Spec", "SPEC-0020:IT-09")]
    public async Task Status_diferente_de_200_vira_excecao_com_ele(HttpStatusCode status)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await ScriptedServer.StartAsync(
            [(200, ConnectedAnswer), ((int)status, "")], cancellationToken);
        var tv = await server.Control.ConnectTvAsync("rock", cancellationToken);

        Func<Task> sync = () => tv.SyncAsync(new TvBeat(), cancellationToken);
        (await sync.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(status);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-09")]
    public async Task Duas_TVs_mandam_cada_uma_o_proprio_codigo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await ScriptedServer.StartAsync(
            [(200, """{ "token": "um" }"""), (200, """{ "token": "dois" }"""), (200, BrakedAnswer), (200, BrakedAnswer)], cancellationToken);
        var one = await server.Control.ConnectTvAsync("rock", cancellationToken);
        var other = await server.Control.ConnectTvAsync("samba", cancellationToken);

        await one.SyncAsync(new TvBeat(), cancellationToken);
        await other.SyncAsync(new TvBeat(), cancellationToken);
        server.Requests.Skip(2).Select(request => request.Cookie).Should().Equal("juker-tv=um", "juker-tv=dois");
    }

    private static void ShouldBeJson(string body, string expected) =>
        JsonNode.DeepEquals(JsonNode.Parse(body), JsonNode.Parse(expected)).Should().BeTrue("o corpo foi {0}", body);
}
