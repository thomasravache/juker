using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>
/// O teto do servidor inteiro: 25 buscas em 60 minutos e 95 por dia de cota, que vira às 05:00 de São Paulo no inverno dos
/// Estados Unidos (SPEC-0014, seção 6). O bar aceita 50 por comanda, e o relógio começa às 09:00 de 1º de janeiro.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ExternalQuotaTests(PostgresFixture db)
{
    // 05:00 de 2 de janeiro em São Paulo.
    private static readonly DateTimeOffset NextQuotaDay = new(2030, 1, 2, 8, 0, 0, TimeSpan.Zero);

    private int _texts;

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Nao_saem_mais_de_25_em_60_minutos_nem_de_95_no_dia_mesmo_depois_de_reiniciar()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await CreateRockAsync(factory);

        // Dado 25 buscas de comandas diferentes, quando vem a 26ª, então ela não sai e não gasta da comanda
        await SendAsync(factory, rock, 25);
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 25);

        // E, 61 minutos depois, volta a sair
        factory.Time.Advance(TimeSpan.FromMinutes(61));
        await SendAsync(factory, rock, 25);
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 50);

        // Dado 95 no dia, com folga na hora, então a 96ª não sai
        foreach (var searches in new[] { 25, 20 })
        {
            factory.Time.Advance(TimeSpan.FromMinutes(61));
            await SendAsync(factory, rock, searches);
        }

        factory.Time.Advance(TimeSpan.FromMinutes(61));
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 95);

        // Nem num segundo host sobre o mesmo banco
        await using var second = new JukerApiFactory(db).UseYouTube(youtube);
        second.UseSetting("ConnectionStrings:juker", factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!);
        second.Time.SetUtcNow(factory.Time.GetUtcNow());
        await ShouldBeClosedAsync(second, rock, youtube, sent: 95);

        // Nem às 04:59 do dia seguinte; às 05:00, sai nos dois
        second.Time.SetUtcNow(NextQuotaDay.AddMinutes(-1));
        await ShouldBeClosedAsync(second, rock, youtube, sent: 95);
        foreach (var host in new[] { second, factory })
        {
            host.Time.SetUtcNow(NextQuotaDay);
            await SendAsync(host, rock, 1);
        }

        youtube.Searches.Should().HaveCount(97);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Trinta_buscas_no_mesmo_instante_nao_passam_das_25_nem_com_dois_bares()
    {
        const int Attempts = 30;
        var ct = TestContext.Current.CancellationToken;
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        VenueInfo[] venues = [await CreateRockAsync(factory), await factory.CreateSambaAsync()];

        var together = new Rendezvous(Attempts);
        var results = await Task.WhenAll(Enumerable.Range(1, Attempts).Select(number => Task.Run(
            async () =>
            {
                var guest = await factory.GuestAsync(venues[number % 2], number);
                await together.ArriveAsync(ct);
                return await factory.SearchOutsideAsync(guest, $"música {number}");
            },
            ct)));

        results.Count(result => result.IsSuccess).Should().Be(25);
        results.Where(result => result.IsFailure).Select(result => result.Error)
            .Should().HaveCount(5).And.OnlyContain(error => error == ExternalShortcuts.Unavailable);
        youtube.Searches.Should().HaveCount(25);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Nova_tentativa_tambem_conta_e_so_sai_se_houver_vaga()
    {
        using var youtube = new ScriptedYouTube().FailsSearch(HttpStatusCode.ServiceUnavailable);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await CreateRockAsync(factory);

        // Dado uma busca com nova tentativa, que conta 2, e mais 22
        await SendAsync(factory, rock, 23);
        youtube.Searches.Should().HaveCount(24);

        // Quando a 25ª falha, então não há vaga para tentar de novo
        youtube.FailsSearch(HttpStatusCode.ServiceUnavailable);
        (await factory.SearchOutsideAsync(rock, 200, "a que falhou")).Error.Should().Be(ExternalShortcuts.Unavailable);

        youtube.Searches.Should().HaveCount(25);
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 25);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Vaga_sem_resposta_ha_mais_de_1_minuto_volta_para_a_comanda_mas_nao_para_a_cota()
    {
        using var silent = new ScriptedYouTube();
        await using var stuck = new JukerApiFactory(db).UseYouTube(silent);
        var rock = await CreateRockAsync(stuck);
        var start = stuck.Time.GetUtcNow();

        // Dado um processo que parou com a busca da comanda 12 no ar, e o que entrou no lugar dele, sobre o mesmo banco
        silent.Hold();
        var lost = stuck.SearchOutsideAsync(rock, 12, "a que ficou no ar");
        await silent.ArriveAsync(1, lost);
        using var youtube = new ScriptedYouTube();
        await using var current = new JukerApiFactory(db).UseYouTube(youtube);
        current.UseSetting("ConnectionStrings:juker", stuck.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!);

        // Então a vaga conta para a comanda até 1 minuto, e depois volta
        current.Time.SetUtcNow(start.AddSeconds(59));
        (await current.CountSearchesLeftAsync(rock, 12)).Should().Be(49);
        current.Time.SetUtcNow(start.AddSeconds(61));
        (await current.CountSearchesLeftAsync(rock, 12)).Should().Be(50);

        // E a chamada saiu: só cabem mais 24 na hora
        await SendAsync(current, rock, 24);
        await ShouldBeClosedAsync(current, rock, youtube, sent: 24);

        silent.Release();
        await lost;
    }

    [Theory]
    [InlineData("quotaExceeded")]
    [InlineData("dailyLimitExceeded")]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Cota_que_o_YouTube_diz_que_acabou_fecha_a_busca_ate_o_dia_virar(string reason)
    {
        using var youtube = new ScriptedYouTube().FailsSearch(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody(reason));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await CreateRockAsync(factory);
        (await factory.SearchOutsideAsync(rock, 12, "Boate Azul")).Error.Should().Be(ExternalShortcuts.Unavailable);

        // Dado o aviso, então nada mais sai: nem na hora, nem 2 horas depois, nem às 04:59 do dia seguinte
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 1);
        factory.Time.Advance(TimeSpan.FromHours(2));
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 1);
        factory.Time.SetUtcNow(NextQuotaDay.AddMinutes(-1));
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 1);

        // E às 05:00 volta
        factory.Time.SetUtcNow(NextQuotaDay);
        await SendAsync(factory, rock, 1);
        youtube.Searches.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Cota_que_acaba_na_nova_tentativa_fecha_o_dia_em_que_ela_saiu()
    {
        using var youtube = new ScriptedYouTube()
            .FailsSearch(HttpStatusCode.ServiceUnavailable)
            .FailsSearch(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody("quotaExceeded"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await CreateRockAsync(factory);

        // Dado uma busca que sai 1 s antes de o dia de cota virar, falha, e tenta de novo já no dia seguinte
        factory.Time.SetUtcNow(NextQuotaDay.AddSeconds(-1));
        youtube.Hold();
        var search = factory.SearchOutsideAsync(rock, 12, "Boate Azul");
        await youtube.ArriveAsync(1, search);
        factory.Time.Advance(TimeSpan.FromSeconds(2));
        youtube.Release();
        (await search).Error.Should().Be(ExternalShortcuts.Unavailable);
        youtube.Searches.Should().HaveCount(2);

        // Quando a segunda recebe o aviso, então é o dia dela que fecha
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 2);
        factory.Time.SetUtcNow(NextQuotaDay.AddDays(1).AddMinutes(-1));
        await ShouldBeClosedAsync(factory, rock, youtube, sent: 2);
        factory.Time.SetUtcNow(NextQuotaDay.AddDays(1));
        await SendAsync(factory, rock, 1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Cota_que_acaba_na_consulta_dos_videos_nao_fecha_o_dia()
    {
        using var youtube = new ScriptedYouTube().FailsVideos(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody("quotaExceeded"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await CreateRockAsync(factory);
        (await factory.SearchOutsideAsync(rock, 12, "Boate Azul")).Error.Should().Be(ExternalShortcuts.Unavailable);
        youtube.Operations.Should().Equal("search", "videos");

        // A cota do videos.list é outra: a busca seguinte sai
        await SendAsync(factory, rock, 1);

        youtube.Searches.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-05")]
    public async Task Outro_403_nao_fecha_a_busca()
    {
        using var youtube = new ScriptedYouTube().FailsSearch(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody("forbidden"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await CreateRockAsync(factory);
        (await factory.SearchOutsideAsync(rock, 12, "Boate Azul")).Error.Should().Be(ExternalShortcuts.Unavailable);

        await SendAsync(factory, rock, 1);

        youtube.Searches.Should().HaveCount(2);
    }

    private static async Task<VenueInfo> CreateRockAsync(JukerApiFactory factory)
    {
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", "50");
        return rock;
    }

    // Textos sempre novos, de comandas que se revezam: nenhuma chega às 50 dela.
    private async Task SendAsync(JukerApiFactory factory, VenueInfo venue, int searches)
    {
        for (var sent = 0; sent < searches; sent++)
        {
            _texts++;
            (await factory.FindOutsideAsync(venue, 1 + (_texts % 5), $"música {_texts}")).Items.Should().ContainSingle();
        }
    }

    private async Task ShouldBeClosedAsync(JukerApiFactory factory, VenueInfo venue, ScriptedYouTube youtube, int sent)
    {
        const int Newcomer = 300;
        (await factory.SearchOutsideAsync(venue, Newcomer, $"música {++_texts}")).Error.Should().Be(ExternalShortcuts.Unavailable);
        youtube.Searches.Should().HaveCount(sent);
        (await factory.CountSearchesLeftAsync(venue, Newcomer)).Should().Be(50, "a busca que não saiu não gasta da comanda");
    }
}
