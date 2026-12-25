using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Juker.TestKit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class TrustedProxyTests(PostgresFixture db)
{
    private const string Networks = "172.30.0.0/24,fd00:6a75::/64";

    [Theory]
    [InlineData("172.30.0.5")]
    [InlineData("::ffff:172.30.0.5")]
    [InlineData("fd00:6a75::5")]
    [Trait("Spec", "SPEC-0009:IT-08")]
    public async Task Do_proxy_configurado_vale_o_ultimo_endereco_que_ele_informa(string remoteAddress)
    {
        await using var host = HostTrusting(Networks);

        // O 1.1.1.1 é o que o cliente forjou; o proxy acrescentou o endereço real no fim
        var connection = await ReadConnectionAsync(host, remoteAddress, "https", "juker.test");

        connection.Should().Be(("203.0.113.9", "https", "juker.test"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-08")]
    public async Task So_o_ultimo_valor_de_cada_cabecalho_conta()
    {
        await using var host = HostTrusting(Networks);

        // O último endereço também é da rede do proxy: nem assim o anterior, que o cliente escolheu, passa a valer
        var connection = await ReadConnectionAsync(
            host, "172.30.0.5", "http, https", "outro.test, juker.test", forwardedFor: "1.1.1.1, 172.30.0.9");

        connection.Should().Be(("172.30.0.9", "https", "juker.test"));
    }

    [Theory]
    [InlineData(Networks, "198.51.100.7")]
    [InlineData(null, "172.30.0.5")]
    [InlineData("", "172.30.0.5")]
    [Trait("Spec", "SPEC-0009:IT-08")]
    public async Task De_outra_rede_ou_sem_a_chave_os_tres_cabecalhos_sao_ignorados(string? networks, string remoteAddress)
    {
        // Dado que, do proxy configurado, os cabeçalhos valem
        await using (var trusting = HostTrusting(Networks))
        {
            (await ReadConnectionAsync(trusting, "172.30.0.5", "https", "juker.test")).Should().Be(("203.0.113.9", "https", "juker.test"));
        }

        // Quando quem não é o proxy os manda, então vale o endereço da conexão
        await using var host = HostTrusting(networks);
        var connection = await ReadConnectionAsync(host, remoteAddress, "https", "juker.test");
        connection.Should().Be((remoteAddress, "http", "localhost"));
    }

    [Theory]
    [InlineData(null, "172.30.0.5", "172.30.0.5", "http", "localhost")]
    [InlineData(Networks, "198.51.100.7", "198.51.100.7", "http", "localhost")]
    [InlineData(Networks, "172.30.0.5", "172.30.0.9", "https", "juker.test")]
    [Trait("Spec", "SPEC-0009:IT-08")]
    public async Task A_opcao_do_ASPNET_que_confia_em_qualquer_um_nao_muda_nada(
        string? networks, string remoteAddress, string network, string scheme, string siteHost)
    {
        // Dado o host com ASPNETCORE_FORWARDEDHEADERS_ENABLED=true, que põe outro middleware de proxy antes de todos
        await using var host = HostTrusting(networks, aspNetForwardedHeaders: true);

        // Então só Juker:TrustedProxies diz em quem confiar, e só o último valor conta
        var connection = await ReadConnectionAsync(host, remoteAddress, "https", "juker.test", forwardedFor: "1.1.1.1, 172.30.0.9");

        connection.Should().Be((network, scheme, siteHost));
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-08")]
    public async Task Conexao_sem_endereco_de_rede_nao_e_do_proxy()
    {
        await using var host = HostTrusting(Networks);

        var connection = await ReadConnectionAsync(host, remoteAddress: null, "https", "juker.test");

        connection.Should().Be(("unknown", "http", "localhost"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-08")]
    public async Task Na_reexecucao_os_cabecalhos_nao_sao_lidos_de_novo()
    {
        // Dado o host que reexecuta a recusa numa página
        await using var host = HostTrusting(
            Networks, configureServices: services => services.AddSingleton<IStartupFilter, ReExecuteFilter>());

        // Quando o proxy repassa um endereço que não existe, de alguém que também está na rede do proxy
        var connection = await ReadConnectionAsync(
            host,
            "172.30.0.7",
            "https",
            "juker.test",
            forwardedFor: "1.1.1.1, 172.30.0.9",
            path: "/nada",
            status: StatusCodes.Status404NotFound);

        // Então a página vê o endereço da primeira passada, e não o que o cliente forjou
        connection.Should().Be(("172.30.0.9", "https", "juker.test"));
    }

    private AccessHost HostTrusting(
        string? networks,
        bool aspNetForwardedHeaders = false,
        Action<IServiceCollection>? configureServices = null) => new(db, configureServices, builder =>
    {
        if (aspNetForwardedHeaders)
        {
            builder.UseSetting("ForwardedHeaders_Enabled", "true");
        }

        if (networks is not null)
        {
            builder.UseSetting("Juker:TrustedProxies", networks);
        }
    });

    private static async Task<(string? Network, string? Scheme, string? Host)> ReadConnectionAsync(
        AccessHost host,
        string? remoteAddress,
        string forwardedProto,
        string forwardedHost,
        string forwardedFor = "1.1.1.1, 203.0.113.9",
        string path = "/_prova/conexao",
        int status = StatusCodes.Status200OK)
    {
        var context = await host.SendAsync(http =>
        {
            http.Connection.RemoteIpAddress = remoteAddress is null ? null : IPAddress.Parse(remoteAddress);
            http.Request.Path = path;
            http.Request.Headers["X-Forwarded-For"] = forwardedFor;
            http.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
            http.Request.Headers["X-Forwarded-Host"] = forwardedHost;
        });

        context.Response.StatusCode.Should().Be(status);
        using var body = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
        return (Read("network"), Read("scheme"), Read("host"));

        string? Read(string name) => body.RootElement.GetProperty(name).GetString();
    }
}
