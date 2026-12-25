using System.Net;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.Fakes;
using Juker.IntegrationTests.Security;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>Quem pode falar como TV, de que bar ela é e o que ela pode mandar.</summary>
[Trait("Category", "Integration")]
public sealed class TvAccessTests(PostgresFixture db)
{
    // {0} é o pedido que toca. Cada corpo tem um defeito só.
    public static TheoryData<string> InvalidBodies =>
    [
        "",
        "null",
        "{",
        """{ "playing": "{0}", "state": "playing", "position": 63.2, """,
        Body(state: "\"dancing\""),
        Body(state: "\"\""),
        Body(state: "null"),
        Body(state: "\"ended,failed\""),
        Body(state: "\"playing, paused\""),
        Body(state: "2"),
        Body(state: "\"2\""),
        Body(position: "-1"),
        Body(position: "-0.001"),
        Body(position: "86400.001"),
        Body(position: "1e999"),
        Body(position: "null"),
        Body(position: "\"muito\""),
        Body(played: "-1"),
        Body(played: "86401"),
        Body(played: "1e999"),
        Body(state: "\"failed\"", failure: "\"explodiu\""),
        Body(state: "\"failed\"", failure: "\"broken,stalled\""),
        Body(state: "\"failed\"", failure: "1"),
        Body(state: "\"failed\"", failure: "\"1\""),
        Body(problem: "\"semLuz\""),
        Body(problem: "\"soundBlocked,playerNotReady\""),
        Body(problem: "0"),
        Body(problem: "\"0\""),
        //// Problemas que só o servidor descobre.
        Body(problem: "\"notAdvancing\""),
        Body(problem: "\"videosFailing\""),
        Body(playing: "\"A\""),
    ];

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-06")]
    public async Task So_a_TV_conectada_chega_nas_duas_rotas()
    {
        // Dado as sessões de um cliente, de uma pessoa da equipe e da TV do rock
        await using var host = new PlaybackHost(db, configure: services => services.AddJukerFake<FakeStaffAccounts>());
        var cancellationToken = TestContext.Current.CancellationToken;
        var guest = host.Sessions.Open(new GuestIdentity(host.Rock.Id, new DateOnly(2030, 1, 1), 12, Guid.NewGuid()));
        var staff = (FakeStaffAccounts)host.Factory.Services.GetRequiredService<IStaffAccounts>();
        var password = Guid.NewGuid().ToString("N");
        staff.Add(new StaffIdentity(Guid.NewGuid(), host.Rock.Id, "Ana"), "ana", password);
        var manager = (await staff.SignInAsync("ana", password, "rede", cancellationToken)).Value.Token;

        // Quando as rotas são chamadas sem cookie, com o do cliente e com o da equipe, então respondem 401
        HttpClient[] refused =
        [
            host.Client(),
            host.Client().UseSession(AccessPolicies.Guest, guest),
            host.Client().UseSession(AccessPolicies.Staff, manager),
            //// O código de outro acesso não vale no cookie da TV.
            host.Client().UseSession(AccessPolicies.Tv, guest),
            host.Client().UseSession(AccessPolicies.Tv, manager),
        ];
        foreach (var client in refused)
        {
            using var stranger = new TvClient(client);
            await stranger.ShouldBeRefusedAsync();
        }

        // E com o da TV, 200
        using var tv = await host.OpenTvAsync(host.Rock);
        await tv.IdleAsync();
        using var qr = await tv.GetQrAsync();
        qr.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-06")]
    public async Task O_bar_e_o_da_sessao_e_nunca_o_do_corpo()
    {
        // Dado uma música tocando em cada bar há 1 min
        await using var host = new PlaybackHost(db);
        using var rock = await host.OpenTvAsync(host.Rock);
        using var samba = await host.OpenTvAsync(host.Samba);
        var ofRock = (await host.RequestAsync(host.Rock, 12, "Do rock", "Do rock 2"))[0].RequestId;
        var ofSamba = await host.RequestAsync(host.Samba, 12, "Do samba", "Do samba 2");
        await rock.IdleAsync();
        await samba.IdleAsync();
        host.Advance(60);

        // Quando a TV do samba avisa o fim da música do rock, com o bar e a pausa a mais no corpo
        using var response = await samba.PostAsync(
            $$"""
            { "playing": "{{ofRock}}", "state": "ended", "position": 60, "played": 60, "failure": null, "problem": null,
              "venue": "rock", "venueId": "{{host.Rock.Id.Value}}", "paused": true }
            """);

        // Então volta a situação do samba, sem pausa, e a música do rock continua
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var reply = await samba.IdleAsync();
        (reply.Venue, reply.Now!.RequestId, reply.Paused).Should().Be(("Bar do Samba", ofSamba[0].RequestId, false));
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be(reply.Text);
        host.Queue.Finished.Should().BeEmpty();
        (await host.StatusAsync(host.Rock)).Paused.Should().BeFalse();

        // E a do samba acaba quando a TV dele manda o próprio pedido
        (await samba.EndAsync(ofSamba[0].RequestId)).Now!.RequestId.Should().Be(ofSamba[1].RequestId);
        host.Queue.Finished.Should().Equal((ofSamba[0].RequestId, FinishReason.Played));
        (await rock.IdleAsync()).Now!.RequestId.Should().Be(ofRock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-06")]
    public async Task Corpo_invalido_da_400_e_nada_muda()
    {
        // Dado A tocando no ponto 62,4
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var a = (await host.RequestAsync(host.Rock, 12, "A", "B"))[0].RequestId;
        await tv.IdleAsync();
        host.Advance(10);
        await tv.PlayAsync(a, 62.4);
        var before = await host.StatusAsync(host.Rock);
        host.Advance(1);

        foreach (var row in InvalidBodies)
        {
            // Quando o corpo tem um defeito, então a resposta é 400, e nem a posição nem a hora da última batida mudam
            var body = row.Data.Replace("{0}", a.ToString(), StringComparison.Ordinal);
            using var response = await tv.PostAsync(body);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, "o corpo é {0}", body);
            await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST", "Dados inválidos.");
            (await host.StatusAsync(host.Rock)).Should().Be(before, "o corpo é {0}", body);
        }

        host.Queue.Finished.Should().BeEmpty();
        (await tv.IdleAsync()).Now!.StartAt.Should().Be(62.4);

        // E o mesmo corpo sem defeito, nas pontas da faixa, é aceito e guardado
        foreach (var position in new[] { 86_400, 0 })
        {
            using var response = await tv.PostAsync(
                Body(position: $"{position}", played: $"{position}").Replace("{0}", a.ToString(), StringComparison.Ordinal));
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await host.StatusAsync(host.Rock)).Position.Should().Be(TimeSpan.FromSeconds(position));
        }
    }

    [Theory]
    [InlineData("playing")]
    [InlineData("state")]
    [InlineData("position")]
    [InlineData("played")]
    [InlineData("failure")]
    [InlineData("problem")]
    [Trait("Spec", "SPEC-0020:IT-06")]
    public async Task Corpo_sem_um_dos_seis_campos_da_400_e_nada_muda(string field)
    {
        // Dado A tocando no ponto 62,4
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var a = (await host.RequestAsync(host.Rock, 12, "A"))[0].RequestId;
        await tv.IdleAsync();
        await tv.PlayAsync(a, 62.4);
        var before = await host.StatusAsync(host.Rock);
        host.Advance(1);

        // Quando falta o campo, então a resposta é 400, e nem a posição nem a hora da última batida mudam
        var body = JsonNode.Parse(Body().Replace("{0}", a.ToString(), StringComparison.Ordinal))!.AsObject();
        var complete = body.ToJsonString();
        body.Remove(field).Should().BeTrue();
        using var refused = await tv.PostAsync(body.ToJsonString());
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await refused.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST", "Dados inválidos.");
        (await host.StatusAsync(host.Rock)).Should().Be(before);

        // E com os seis, com failure e problem nulos, vale
        using var accepted = await tv.PostAsync(complete);
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await host.StatusAsync(host.Rock)).Position.Should().Be(TimeSpan.FromSeconds(70));
    }

    private static string Body(
        string playing = "\"{0}\"",
        string state = "\"playing\"",
        string position = "70",
        string played = "70",
        string failure = "null",
        string problem = "null") =>
        $$"""{ "playing": {{playing}}, "state": {{state}}, "position": {{position}}, "played": {{played}}, "failure": {{failure}}, "problem": {{problem}} }""";
}
