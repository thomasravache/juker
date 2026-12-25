using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Host;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class LogPrivacyTests(PostgresFixture db)
{
    private const string NetworkAddress = "203.0.113.9";
    private const string OtherSite = "https://outro.test";

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-12")]
    public async Task Entrar_usar_e_ser_recusado_nao_deixa_segredo_no_log()
    {
        // Dado um cliente no rock, com outro cookie do navegador junto do da sessão
        using var logs = new RecordingLoggerProvider();
        await using var host = new AccessHost(
            db,
            services => services.AddSingleton<ILoggerProvider>(logs),
            builder => builder.UseSetting("Juker:PublicUrl", AccessHost.Site));
        var token = host.OpenGuest();
        var otherCookie = Guid.NewGuid().ToString("N");
        var cookies = $"outro={otherCookie}; __Host-juker-cliente={token}";

        // Quando ele entra, usa a sessão e tenta outro bar
        (await PostAsync(host, "/_prova/entrar", cookies: null, new { policy = AccessPolicies.Guest, token }))
            .Should().Be(StatusCodes.Status204NoContent);
        (await SendAsync(host, HttpMethods.Get, AccessHost.GuestProbe, cookies)).Should().Be(StatusCodes.Status200OK);
        (await SendAsync(host, HttpMethods.Get, "/b/samba/_prova", cookies)).Should().Be(StatusCodes.Status303SeeOther);

        // E volta com o mesmo código depois de sair
        await host.Sessions.LeaveAsync(token, TestContext.Current.CancellationToken);
        (await SendAsync(host, HttpMethods.Get, AccessHost.GuestProbe, cookies)).Should().Be(StatusCodes.Status303SeeOther);
        (await SendAsync(host, HttpMethods.Get, $"{AccessHost.GuestProbe}/entrou", cookies)).Should().Be(StatusCodes.Status200OK);

        // E tenta entrar sem HTTPS, e outro site usa o navegador dele
        (await PostAsync(host, "/_prova/entrar", cookies: null, new { policy = AccessPolicies.Guest, token }, scheme: "http"))
            .Should().Be(StatusCodes.Status204NoContent);
        (await SendAsync(host, HttpMethods.Post, AccessHost.GuestProbe, cookies, OtherSite)).Should().Be(StatusCodes.Status403Forbidden);

        // Então o aviso da recusa está no log, com o que ajuda a achar um endereço mal configurado
        var warning = logs.Records.Should()
            .ContainSingle(record => record.Level == LogLevel.Warning && record.Message.Contains("CROSS_SITE", StringComparison.Ordinal))
            .Subject;
        warning.Message.Should().ContainAll("POST", AccessHost.GuestProbe, OtherSite, AccessHost.Site);

        // E nenhuma mensagem tem o código da sessão, o cabeçalho Cookie ou o endereço de rede
        logs.Records.Should().AllSatisfy(record => record.FullText.Should().NotContainAny(token, otherCookie, NetworkAddress));
    }

    private static Task<int> PostAsync(AccessHost host, string path, string? cookies, object body, string scheme = "https") =>
        SendAsync(host, HttpMethods.Post, path, cookies, body: JsonSerializer.Serialize(body), scheme: scheme);

    // Pelo servidor de teste, e não pelo HttpClient: só assim o teste escolhe o endereço de quem conecta.
    private static async Task<int> SendAsync(
        AccessHost host,
        string method,
        string path,
        string? cookies,
        string? origin = null,
        string? body = null,
        string scheme = "https")
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(body ?? string.Empty));
        var context = await host.SendAsync(http =>
        {
            http.Connection.RemoteIpAddress = IPAddress.Parse(NetworkAddress);
            http.Request.Method = method;
            http.Request.Scheme = scheme;
            http.Request.Host = new HostString("juker.test");
            http.Request.Path = path;
            if (cookies is not null)
            {
                http.Request.Headers.Cookie = cookies;
            }

            if (origin is not null)
            {
                http.Request.Headers.Origin = origin;
            }

            if (body is not null)
            {
                http.Request.ContentType = "application/json";
                http.Request.ContentLength = content.Length;
                http.Request.Body = content;
                http.Features.Set<IHttpRequestBodyDetectionFeature>(new RequestWithBody());
            }
        });
        return context.Response.StatusCode;
    }
}
