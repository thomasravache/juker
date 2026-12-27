using System.Net;
using AwesomeAssertions;
using Juker.Infrastructure.Jobs;
using Juker.Infrastructure.Telemetry;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary>Os avisos do servidor: respostas 500 e tarefas diárias.</summary>
[Trait("Category", "Integration")]
public sealed class ServerAlertsTests(PostgresFixture db)
{
    private const string JobFailed = "A tarefa diária prova falhou.";

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-06")]
    public async Task Mais_de_10_erros_em_5_min_geram_um_aviso_e_5_min_sem_nenhum_geram_a_volta()
    {
        // Dado um Juker em que a lista de bares e a página do bar quebram, e uma checagem de saúde que falha
        await using var inbox = await AlertInbox.StartAsync();
        var broken = new BrokenServices { Venues = true };
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri, configure: factory => factory.ConfigureServices(services =>
        {
            services.Wrap<IVenuesModule>((inner, _) => broken.Wrap(inner));
            services.AddScoped<IConnectedVenues, BrokenServices.NoVenues>();
            services.AddHealthChecks().AddCheck("quebrada", () => HealthCheckResult.Unhealthy());
        }));
        using var browser = host.Client();

        // Quando às 09:00 há dez respostas 500, dez 404 e dez 503, então nada sai
        await GetAsync(browser, "/b/rock", HttpStatusCode.InternalServerError, times: 10);
        await GetAsync(browser, "/nada-aqui", HttpStatusCode.NotFound, times: 10);
        await GetAsync(browser, "/health/ready", HttpStatusCode.ServiceUnavailable, times: 10);
        await host.CheckAsync();
        inbox.Calls.Should().BeEmpty();

        // E a lista de bares que falhou está no log
        host.Log.ShouldSay(BrokenServices.ListReason);

        // Quando vem a 11ª, então sai o aviso, e mais um erro às 09:04 não gera outro
        await GetAsync(browser, "/b/rock", HttpStatusCode.InternalServerError);
        await host.CheckAsync();
        inbox.Texts.Should().Equal("O Juker respondeu com erro 11 vezes em 5 min.");
        host.MoveTo("09:04:00");
        await GetAsync(browser, "/b/rock", HttpStatusCode.InternalServerError);
        await host.CheckAsync();
        inbox.Calls.Should().ContainSingle();

        // Quando passam 5 min sem nenhum, então sai a volta, contada desde o primeiro
        await host.CheckAtAsync("09:08:59");
        inbox.Calls.Should().ContainSingle();
        await host.CheckAtAsync("09:09:00");
        inbox.Texts.Should().Equal(
            "O Juker respondeu com erro 11 vezes em 5 min.", "O Juker voltou a responder sem erro (9 min).");
        await host.CheckAtAsync("09:15:00");
        inbox.Calls.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-06")]
    public async Task Erro_conta_tambem_quando_a_propria_pagina_de_erro_quebra()
    {
        // Dado um Juker em que quebram a página do bar e a página de erro
        await using var inbox = await AlertInbox.StartAsync();
        var broken = new BrokenServices { Venues = true };
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri, configure: factory => factory.ConfigureServices(services =>
        {
            services.Wrap<IVenuesModule>((inner, _) => broken.Wrap(inner));
            services.AddScoped<IComponentActivator, BrokenErrorPage>();
        }));
        using var browser = host.Client();

        // Quando 11 pedidos quebram: com ninguém para responder, a exceção chega ao servidor, que daria o 500
        for (var turn = 0; turn < 11; turn++)
        {
            var open = () => browser.GetAsync(new Uri("/b/rock", UriKind.Relative), TestContext.Current.CancellationToken);
            (await open.Should().ThrowAsync<InvalidOperationException>()).WithMessage(BrokenServices.VenuesReason);
        }

        host.Log.ShouldSay(BrokenErrorPage.Reason);

        // Então os 11 contam
        await host.CheckAsync();
        inbox.Texts.Should().Equal("O Juker respondeu com erro 11 vezes em 5 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-06")]
    public async Task Bar_que_nao_da_para_ler_nao_impede_os_outros_avisos_que_saem_na_ordem()
    {
        // Dado três bares, criados fora da ordem dos nomes, com a TV calada desde as 09:00
        await using var inbox = await AlertInbox.StartAsync();
        var broken = new BrokenServices();
        var outcome = new ProofJob.Outcome { Fails = true };
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri, configure: factory => factory.ConfigureServices(services =>
        {
            services.Wrap<IVenuesModule>((inner, _) => broken.Wrap(inner));
            services.Wrap<IPlaybackModule>((inner, _) => broken.Wrap(inner));
            services.AddSingleton(outcome).AddDailyJob<ProofJob>();
        }));
        foreach (var (slug, name) in new[] { ("samba", "Bar do Samba"), ("axe", "Bar do Axé"), ("rock", "Bar do Rock") })
        {
            using var tv = await host.ConnectTvAsync(await host.AddBarAsync(slug, name));
            await tv.PlayAsync();
        }

        await host.CheckAsync();
        inbox.Calls.Should().BeEmpty();

        // Quando às 09:05 o do Axé não dá para ler, há 11 erros e uma tarefa falhou
        host.MoveTo("09:05:00");
        using var browser = host.Client();
        broken.Venues = true;
        await GetAsync(browser, "/b/rock", HttpStatusCode.InternalServerError, times: 11);
        broken.Venues = false;
        await RunJobsAsync(host);
        broken.StatusOf = (await host.CallAsync((IVenuesModule venues, CancellationToken ct) => venues.FindBySlugAsync("axe", ct)))!.Id;
        await host.CheckAsync();

        // Então saem os outros: bares pelo nome, erros e tarefas
        string[] sent =
        [
            "TV do Bar do Rock sem sinal há 5 min.",
            "TV do Bar do Samba sem sinal há 5 min.",
            "O Juker respondeu com erro 11 vezes em 5 min.",
            JobFailed,
        ];
        inbox.Texts.Should().Equal(sent);
        host.Log.ShouldSay(BrokenServices.StatusReason);

        // E o do Axé, quando dá para ler de novo, ainda tem o problema a avisar
        broken.StatusOf = null;
        await host.CheckAsync();
        inbox.Texts.Should().Equal([.. sent, "TV do Bar do Axé sem sinal há 5 min."]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-07")]
    public async Task Tarefa_que_falha_dois_dias_gera_um_aviso_e_a_volta_quando_funciona()
    {
        await using var inbox = await AlertInbox.StartAsync();
        var outcome = new ProofJob.Outcome { Fails = true };
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri, configure: factory => factory.ConfigureServices(
            services => services.AddSingleton(outcome).AddDailyJob<ProofJob>()));

        // Quando ela falha, então sai o aviso
        await RunJobsAsync(host);
        await host.CheckAsync();
        inbox.Texts.Should().Equal(JobFailed);

        // Quando ela falha no dia seguinte, então nada
        host.MoveTo("09:00:00", day: 2);
        await RunJobsAsync(host);
        await host.CheckAsync();
        inbox.Calls.Should().ContainSingle();

        // Quando ela funciona, então sai a volta, uma vez
        host.MoveTo("09:00:00", day: 3);
        outcome.Fails = false;
        await RunJobsAsync(host);
        await host.CheckAsync();
        await RunJobsAsync(host);
        await host.CheckAsync();
        inbox.Texts.Should().Equal(JobFailed, "A tarefa diária prova voltou a funcionar.");
    }

    // Pelo executor, e não pelo RunDailyJobsAsync, que lança quando uma tarefa falha.
    private static Task<IReadOnlyList<string>> RunJobsAsync(AlertsHost host) =>
        host.Factory.Services.GetRequiredService<DailyJobRunner>().RunAsync(TestContext.Current.CancellationToken);

    private static async Task GetAsync(HttpClient browser, string path, HttpStatusCode expected, int times = 1)
    {
        for (var turn = 0; turn < times; turn++)
        {
            using var response = await browser.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
            response.StatusCode.Should().Be(expected);
        }
    }
}
