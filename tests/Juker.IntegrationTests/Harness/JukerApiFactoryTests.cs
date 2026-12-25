using System.Net;
using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.TestKit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Harness;

[Trait("Category", "Integration")]
public sealed class JukerApiFactoryTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0003:IT-03")]
    public async Task Factory_sobe_o_host_real_com_banco_da_classe_FakeTimeProvider_e_dispatcher_desligado()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado a JukerApiFactory com o banco da classe e o relógio controlado que ela expõe
        await using var factory = new JukerApiFactory(db);
        var time = factory.Time;
        time.Should().NotBeNull();

        // Quando o host real sobe, então /health/ready responde 200 (Postgres do banco da classe)
        using var client = factory.CreateClient();
        using var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), cancellationToken);
        ready.StatusCode.Should().Be(HttpStatusCode.OK);

        // E o host usa o banco da classe (clonado do modelo), não o juker_template nem outro banco
        var database = new NpgsqlConnectionStringBuilder(factory.Services.GetRequiredService<NpgsqlDataSource>().ConnectionString).Database;
        database.Should().StartWith("juker_").And.NotBe("juker_template");

        // E o TimeProvider resolvido é o FakeTimeProvider exposto pela factory
        factory.Services.GetRequiredService<TimeProvider>().Should().BeSameAs(time);

        // E Outbox:DispatcherEnabled está configurado como falso
        var dispatcherEnabled = factory.Services.GetRequiredService<IConfiguration>()["Outbox:DispatcherEnabled"];
        bool.TryParse(dispatcherEnabled, out var enabled).Should().BeTrue("Outbox:DispatcherEnabled deve estar definido");
        enabled.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0031:IT-01")]
    public async Task Cookie_com_validade_pelo_relogio_de_teste_volta_na_chamada_seguinte()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado a factory com o relógio de teste em 2030, à frente do relógio da máquina que o cliente HTTP usa
        await using var factory = new JukerApiFactory(db);
        factory.Time.GetUtcNow().Should().Be(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

        // E uma rota de teste que grava um cookie com validade de 12 h
        factory.ConfigureServices(services => services.AddSingleton<IStartupFilter, CookieRoute>());
        using var client = factory.CreateClient();

        // Quando o mesmo cliente chama a rota duas vezes
        var first = await client.GetStringAsync(new Uri(CookieRoute.Path, UriKind.Relative), cancellationToken);
        var second = await client.GetStringAsync(new Uri(CookieRoute.Path, UriKind.Relative), cancellationToken);

        // Então a segunda leva o cookie que a primeira gravou
        first.Should().Be(CookieRoute.WithoutCookie);
        second.Should().Be(CookieRoute.WithCookie);
    }

    [Fact]
    [Trait("Spec", "SPEC-0031:IT-02")]
    public async Task ConfigureServices_troca_servicos_do_host_na_ordem_das_chamadas_e_recusa_a_troca_tardia()
    {
        // Dado duas trocas de um serviço que o host já registra
        await using var factory = new JukerApiFactory(db);
        var last = new FixedIdGenerator();
        factory.ConfigureServices(services => services.AddSingleton<IIdGenerator>(new FixedIdGenerator()));
        factory.ConfigureServices(services => services.AddSingleton<IIdGenerator>(last));

        // Quando o host sobe, então vale a segunda
        using var client = factory.CreateClient();
        factory.Services.GetRequiredService<IIdGenerator>().Should().BeSameAs(last);

        // E uma troca com o host já criado é recusada
        var late = () => factory.ConfigureServices(services => services.AddSingleton<IIdGenerator>(new FixedIdGenerator()));
        late.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Be("ConfigureServices deve ser chamado antes de o host ser criado (CreateClient/Services).");
    }

    private sealed class FixedIdGenerator : IIdGenerator
    {
        public Guid NewId() => Guid.Empty;
    }

    /// <summary>Rota de teste na frente do host: diz se o pedido trouxe o cookie e o grava com 12 h de validade.</summary>
    private sealed class CookieRoute(TimeProvider time) : IStartupFilter
    {
        public const string Path = "/prova-do-cookie";
        public const string WithCookie = "com cookie";
        public const string WithoutCookie = "sem cookie";

        private const string CookieName = "prova";
        private static readonly TimeSpan Validity = TimeSpan.FromHours(12);

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UseRouting();
            app.UseEndpoints(endpoints => endpoints.MapGet(Path, Answer).AllowAnonymous());
            next(app);
        };

        private string Answer(HttpContext context)
        {
            var answer = context.Request.Cookies.ContainsKey(CookieName) ? WithCookie : WithoutCookie;
            context.Response.Cookies.Append(CookieName, "1", new CookieOptions { Expires = time.GetUtcNow() + Validity });
            return answer;
        }
    }
}
