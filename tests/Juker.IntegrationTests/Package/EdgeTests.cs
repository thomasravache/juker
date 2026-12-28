using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O <c>Caddyfile</c> de verdade, com um segundo Caddy no lugar do Juker que responde o que recebeu: assim dá para ver o que
/// passa, o que não passa e o que acontece com o Juker fora do ar.
/// </summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
public sealed partial class EdgeTests : IAsyncLifetime
{
    private const string ForgedAddress = "203.0.113.9";
    private const string ClientHeader = "X-Prova-Cliente";

    private const string Override = """
        services:
          juker:
            command: ["caddy", "run", "--config", "/etc/caddy/eco.caddyfile"]
            volumes:
              - ./eco.caddyfile:/etc/caddy/eco.caddyfile:ro
        """;

    // Vários valores do mesmo cabeçalho saem separados por vírgula.
    private const string Echo = """
        {
          admin off
        }
        :8080 {
          @cortada path /cortada
          header @cortada Content-Length 1000
          respond @cortada "só o começo"
          @grande path /grande/*
          respond @grande "GRANDE"
          respond "eco|{http.request.header.X-Forwarded-For}|{http.request.header.X-Forwarded-Proto}|{http.request.uri}|"
        }
        """;

    // Não cabe no que o sistema guarda para um cliente que parou de ler.
    private static readonly string LargeAnswer = new('x', 500_000);

    private readonly BarPackage _package = new("localhost");

    // Um valor que só este teste conhece: se aparecer no log do Caddy, foi o cabeçalho do cliente que vazou.
    private readonly string _clientMark = Guid.NewGuid().ToString("N");

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _package.DisposeAsync();

    [Fact(Timeout = 600_000)]
    [Trait("Spec", "SPEC-0035:IT-04")]
    public async Task Caddy_fecha_os_enderecos_internos_troca_o_endereco_forjado_e_avisa_quando_o_Juker_esta_fora()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o mesmo compose.yaml e o mesmo Caddyfile, com o eco no lugar do Juker
        await StartWithEchoAsync(cancellationToken);
        using var client = _package.CreateClient();

        // Quando o cliente forja o endereço dele, então chega um endereço só, que não é esse, e o HTTPS
        var arrived = await ArrivedAddressAsync(client, cancellationToken);
        arrived.Should().NotBe(ForgedAddress);
        IPAddress.TryParse(arrived, out _).Should().BeTrue("chega um endereço só, e chegou '{0}'", arrived);

        // E os endereços internos param no Caddy, em maiúsculas também
        string[] closed = ["/_test", "/_test/ping", "/_TEST/ping", "/_diag", "/_diag/modules", "/health", "/health/ready", "/HEALTH/live"];
        foreach (var path in closed)
        {
            using var refused = await client.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
            refused.StatusCode.Should().Be(HttpStatusCode.NotFound, "{0} é interno", path);
            (await refused.Content.ReadAsStringAsync(cancellationToken)).Should().BeEmpty("{0} não chega ao Juker", path);
        }

        // Mas um nome só parecido passa
        using var similar = await client.GetAsync(new Uri("/healthy", UriKind.Relative), cancellationToken);
        similar.StatusCode.Should().Be(HttpStatusCode.OK);
        (await similar.Content.ReadAsStringAsync(cancellationToken)).Should().Contain("|/healthy|");

        // Quando a resposta do Juker é cortada no meio, um erro que o Caddy escreve no registro padrão, e não no dos erros tratados
        var cut = async () => await client.SendAsync(Request(HttpMethod.Get, "/cortada"), cancellationToken);
        await cut.Should().ThrowAsync<HttpRequestException>("a resposta não chega inteira");

        // E quando o Juker para
        await _package.ComposeAsync(cancellationToken, "stop", "juker");

        // Então quem abre uma página vê o aviso, e ela tenta de novo sozinha
        using var get = await client.SendAsync(Request(HttpMethod.Get), cancellationToken);
        await ShouldBeTheNoticeAsync(get, "O Juker está voltando. Esta página tenta de novo sozinha.", cancellationToken);
        BarPackage.HeaderOf(get, "Refresh").Should().Be("5");

        // E quem mandou um formulário não o manda de novo sem querer
        using var post = await client.SendAsync(Request(HttpMethod.Post), cancellationToken);
        await ShouldBeTheNoticeAsync(post, "O Juker está voltando. Volte e tente de novo em 1 minuto.", cancellationToken);
        BarPackage.HeaderOf(post, "Refresh").Should().BeEmpty();

        // E o log do Caddy tem os dois erros, sem nada que diga quem era o cliente
        var log = "";
        var logged = await BarPackage.WaitUntilAsync(
            async () =>
            {
                log = await _package.ComposeAsync(cancellationToken, "logs", "--no-log-prefix", "caddy");
                return BadGateway().IsMatch(log) && log.Contains("aborting with incomplete response", StringComparison.Ordinal);
            },
            TimeSpan.FromSeconds(10),
            cancellationToken);
        logged.Should().BeTrue("o erro 502 e o da resposta cortada precisam estar no log do Caddy:\n{0}", log);
        log.Should().NotContain(ForgedAddress).And.NotContain(_clientMark).And.NotContain("handled request", "não há log de acesso");
        Mentions(log, arrived).Should().BeFalse("o endereço {0} é o do cliente:\n{1}", arrived, log);
    }

    [Fact(Timeout = 600_000)]
    [Trait("Spec", "SPEC-0035:IT-04")]
    public async Task Endereco_de_quem_some_no_meio_da_resposta_nao_fica_no_log_nem_dentro_do_texto_do_erro()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o eco com uma resposta grande, e o contêiner do Caddy chamado direto, sem o intermediário da porta publicada
        await StartWithEchoAsync(cancellationToken);
        var addresses = await _package.InspectAsync(
            "caddy", "{{range .NetworkSettings.Networks}}{{.IPAddress}} {{.GlobalIPv6Address}}{{end}}", cancellationToken);
        var servers = addresses.Split(' ').Select(IPAddress.Parse).ToList();
        servers.Select(server => server.AddressFamily).Should().Equal(AddressFamily.InterNetwork, AddressFamily.InterNetworkV6);

        // Quando um cliente em IPv4 e um em IPv6 somem no meio dela
        var clients = new List<IPAddress>();
        var log = "";
        foreach (var server in servers)
        {
            var path = $"/grande/{server.AddressFamily}";
            var logged = await BarPackage.WaitUntilAsync(
                async () =>
                {
                    clients.Add(await VanishingClient.AskAndVanishAsync(server, _package.Domain, path, cancellationToken));
                    log = await _package.ComposeAsync(cancellationToken, "logs", "--no-log-prefix", "caddy");
                    return log.Split('\n').Any(line => line.Contains($"\"{path}\"", StringComparison.Ordinal) && ConnectionLost().IsMatch(line));
                },
                TimeSpan.FromSeconds(20),
                cancellationToken);

            // Então o erro está no log, com o motivo
            logged.Should().BeTrue("o log precisa dizer por que a resposta de {0} parou:\n{1}", path, log);
        }

        // E nenhum campo tem o endereço deles
        var leaked = clients.Distinct().Where(client => Mentions(log, client.ToString())).ToList();
        leaked.Should().BeEmpty("nada no log diz quem era o cliente:\n{0}", string.Join('\n', log.Split('\n').Where(line => line.Contains("/grande/", StringComparison.Ordinal))));
    }

    [Fact(Timeout = 600_000)]
    [Trait("Spec", "SPEC-0006:IT-05")]
    public async Task Acesso_que_pede_outro_nome_nao_aparece_no_log_do_conteiner()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string OtherSite = "outro.exemplo";

        // Dado o pacote com o eco. O HttpClient usaria o outro nome também no TLS, que o Caddy recusa: por isso o curl
        await StartWithEchoAsync(cancellationToken);

        // Quando alguém pede outro nome pela porta do site
        var other = await ChildProcess.RunAsync(
            "curl",
            ["--silent", "--show-error", "--insecure", "--ipv4", "--noproxy", "*", "--header", $"Host: {OtherSite}", $"{_package.PublicUrl}/b/rock?comanda=12"],
            _package.Folder.Elsewhere,
            cancellationToken);
        other.ExitCode.Should().Be(0, "o Caddy precisa atender. Tela:\n{0}", other.Screen);
        other.Output.Should().BeEmpty("o pedido não chega ao Juker");

        // E depois acontece um erro que o log mostra: quando ele está lá, o que veio antes também estaria
        using var client = _package.CreateClient();
        var cut = async () => await client.SendAsync(Request(HttpMethod.Get, "/cortada"), cancellationToken);
        await cut.Should().ThrowAsync<HttpRequestException>("a resposta não chega inteira");
        var log = "";
        var logged = await BarPackage.WaitUntilAsync(
            async () => (log = await _package.ComposeAsync(cancellationToken, "logs", "--no-log-prefix", "caddy"))
                .Contains("aborting with incomplete response", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10),
            cancellationToken);
        logged.Should().BeTrue("o erro da resposta cortada precisa estar no log do Caddy:\n{0}", log);

        // Então o acesso não está no log do contêiner
        log.Should().NotContainAny(OtherSite, "comanda", "handled request");
    }

    /// <summary>Se o log tem este endereço, e não só um que começa ou acaba igual.</summary>
    internal static bool Mentions(string log, string address) =>
        Regex.IsMatch(log, $@"(?<![\d.]){Regex.Escape(address)}(?!\d)", RegexOptions.None, TimeSpan.FromSeconds(1));

    private async Task StartWithEchoAsync(CancellationToken cancellationToken)
    {
        var folder = _package.Folder;
        folder.SetVariable("JUKER_DOMAIN", _package.Domain);
        folder.SetVariable("JUKER_CONTACT", $"'{PackageFolder.Contact}'");
        folder.SetVariable("JUKER_DB_PASSWORD", Guid.NewGuid().ToString("N"));
        _package.UseTestNetwork();

        var config = await folder.ComposeAsync(
            ["config", "--services"],
            cancellationToken,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_IMAGE"] = "juker:nenhuma" });
        config.Output.Split('\n').Should().Contain(["juker", "caddy"], "o compose.yaml tem os serviços do pacote. Tela:\n{0}", config.Screen);

        folder.SetVariable("JUKER_IMAGE", await _package.TagAsync(await _package.CaddyImageAsync(cancellationToken), cancellationToken));
        await File.WriteAllTextAsync(Path.Combine(folder.Deploy, "compose.override.yaml"), Override, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(folder.Deploy, "eco.caddyfile"), Echo.Replace("GRANDE", LargeAnswer, StringComparison.Ordinal), cancellationToken);

        var up = await folder.ComposeAsync(["up", "--detach"], cancellationToken);
        up.ExitCode.Should().Be(0, "o pacote precisa subir. Tela:\n{0}", up.Screen);
        (await _package.HomeStatusAsync(cancellationToken)).Should().Be(HttpStatusCode.OK, "o eco precisa responder pelo Caddy");
    }

    private async Task<string> ArrivedAddressAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var response = await client.SendAsync(Request(HttpMethod.Get), cancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var received = (await response.Content.ReadAsStringAsync(cancellationToken)).Split('|');
        received[0].Should().Be("eco");
        received[2].Should().Be("https");
        received[3].Should().Be("/");
        return received[1];
    }

    private HttpRequestMessage Request(HttpMethod method, string path = "/")
    {
        var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Add("X-Forwarded-For", ForgedAddress);
        request.Headers.Add(ClientHeader, _clientMark);
        return request;
    }

    private static async Task ShouldBeTheNoticeAsync(HttpResponseMessage response, string text, CancellationToken cancellationToken)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        response.Content.Headers.ContentType?.ToString().Should().Be("text/html; charset=utf-8");
        response.Headers.CacheControl?.ToString().Should().Be("no-store");
        (await response.Content.ReadAsStringAsync(cancellationToken)).Should().Contain(text);
    }

    [GeneratedRegex(@"""error"":\s*""[^""]*(connection reset by peer|broken pipe)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ConnectionLost();

    [GeneratedRegex(@"""status"":\s*502", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BadGateway();
}
