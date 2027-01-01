using System.Runtime.Versioning;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>A entrada do servidor com dois sites atrás dela: o Juker de verdade e um app de exemplo.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class EntryTests(SharedEntry shared) : IClassFixture<SharedEntry>
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string JukerLog = "/registros/juker/acesso.log";
    private const string SampleLog = "/registros/exemplo/acesso.log";
    private const string JukerHome = $"https://{SharedEntry.JukerSite}/";
    private const string SampleHome = $"https://{SharedEntry.SampleSite}/";
    private const int AttemptsAllowed = 5;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task Preparar_servidor_escreve_o_env_e_poe_na_entrada_o_site_com_uma_copia_do_miolo()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // O pacote atende só por dentro, e o Juker sabe o endereço de verdade
        var env = shared.PreparedEnv;
        env.Should().Contain(["JUKER_DOMAIN=localhost", $"JUKER_PUBLIC_URL=https://{SharedEntry.JukerSite}", $"JUKER_CONTACT='{PackageFolder.Contact}'"]);
        env.Should().ContainSingle(line => line.StartsWith("JUKER_DB_PASSWORD=", StringComparison.Ordinal))
            .Which.Should().MatchRegex("^JUKER_DB_PASSWORD=[0-9a-f]{64}$", "a senha do banco é sorteada");
        env.Should().ContainSingle(line => line.StartsWith("JUKER_HTTP_PORT=", StringComparison.Ordinal))
            .Which.Should().MatchRegex(@"^JUKER_HTTP_PORT=127\.0\.0\.1:\d+$");
        env.Should().ContainSingle(line => line.StartsWith("JUKER_HTTPS_PORT=", StringComparison.Ordinal))
            .Which.Should().MatchRegex(@"^JUKER_HTTPS_PORT=127\.0\.0\.1:\d+$");
        env.Should().Contain(line => line.StartsWith("COMPOSE_FILE=", StringComparison.Ordinal) && line.Contains("compose.servidor.yaml", StringComparison.Ordinal));
        string.Join('\n', env).Should().Contain(shared.JukerNetwork.SubnetV4).And.Contain(shared.JukerNetwork.SubnetV6);
        shared.PreparedEnvMode.Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);

        // E a entrada tem o nome do site num arquivo e, na pasta dela, o mesmo miolo que o pacote usa
        var sites = Path.Combine(shared.Entry, "sites");
        (await File.ReadAllTextAsync(Path.Combine(sites, "juker.caddy"), Cancellation)).Should().Contain(SharedEntry.JukerSite);
        var core = (await File.ReadAllLinesAsync(Path.Combine(shared.Juker, "site.caddy"), Cancellation)).Select(line => line.Trim()).Where(IsRule).ToList();
        var copied = Directory.EnumerateFiles(sites, "*", SearchOption.AllDirectories).SelectMany(File.ReadAllLines).Select(line => line.Trim()).ToList();
        core.Should().NotBeEmpty().And.BeSubsetOf(copied);

        static bool IsRule(string line) => line.Length > 0 && !line.StartsWith('#');
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task Cada_nome_abre_o_seu_site_e_os_enderecos_internos_do_Juker_ficam_fechados()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var phone = shared.PhoneA;

        foreach (var address in (string[])[phone.V4, phone.V6])
        {
            var juker = await shared.GetAsync(phone, address, JukerHome, Cancellation);
            juker.Status.Should().Be(200, "a tela mostrou:\n{0}", juker.Screen);
            juker.Screen.Should().Contain("Juker").And.NotContain(SharedEntry.SamplePage);

            var sample = await shared.GetAsync(phone, address, SampleHome, Cancellation);
            sample.Status.Should().Be(200, "a tela mostrou:\n{0}", sample.Screen);
            sample.Screen.Should().Contain(SharedEntry.SamplePage);
        }

        foreach (var path in (string[])["health/ready", "_test/ping"])
        {
            (await shared.GetAsync(phone, phone.V4, JukerHome + path, Cancellation)).Status.Should().Be(404, "{0} é interno", path);
        }
    }

    [Theory(Timeout = TestTimeoutMilliseconds)]
    [InlineData("IPv4")]
    [InlineData("IPv6")]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task Cada_celular_tem_o_proprio_limite_de_tentativas_mesmo_forjando_o_endereco(string family)
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var (first, second) = family is "IPv4" ? (shared.PhoneA.V4, shared.PhoneB.V4) : (shared.PhoneA.V6, shared.PhoneB.V6);

        // Quando um celular erra a senha, cada vez dizendo que vem de outro lugar
        for (var attempt = 1; attempt <= AttemptsAllowed; attempt++)
        {
            (await SignInAsync(shared.PhoneA, first, $"203.0.113.{attempt}")).Should().Be(422, "a tentativa {0} ainda é respondida", attempt);
        }

        // Então a sexta é barrada, porque vale o endereço da conexão
        (await SignInAsync(shared.PhoneA, first, "203.0.113.200")).Should().Be(429);

        // E o outro celular, com o mesmo usuário, ainda tenta, até dizendo que é o primeiro
        (await SignInAsync(shared.PhoneB, second, first)).Should().Be(422);

        async Task<int> SignInAsync(Phone phone, string address, string forged) =>
            (await shared.GetAsync(phone, address, $"{JukerHome}admin/entrar", Cancellation, $"usuario=gerente-{family}&senha=errada", forged)).Status;
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task Registro_de_acesso_e_um_por_app_e_nenhum_outro_diz_quem_era_o_cliente()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var (a, b) = (shared.PhoneA, shared.PhoneB);
        var jukerBefore = (await AccessesAsync(JukerLog)).Length;
        var sampleBefore = (await AccessesAsync(SampleLog)).Length;

        // Quando dois celulares pedem o Juker, e dois, o exemplo
        await shared.GetAsync(a, a.V4, JukerHome, Cancellation);
        await shared.GetAsync(b, b.V6, JukerHome, Cancellation);
        await shared.GetAsync(b, b.V4, SampleHome, Cancellation);
        await shared.GetAsync(a, a.V6, SampleHome, Cancellation);

        // Então cada registro tem só os do app dele, com a hora, o endereço e a porta
        (await AddedAsync(JukerLog, jukerBefore, 2)).Should().BeEquivalentTo(a.V4, b.V6);
        (await AddedAsync(SampleLog, sampleBefore, 2)).Should().BeEquivalentTo(b.V4, a.V6);

        // Quando o Juker está parado, então o acesso também é registrado
        await SharedEntry.ComposeAsync(shared.Juker, Cancellation, "stop", "--timeout", "5", "juker");
        (await shared.GetAsync(a, a.V4, JukerHome, Cancellation)).Status.Should().Be(502);
        (await shared.GetAsync(b, b.V6, JukerHome, Cancellation)).Status.Should().Be(502);
        (await AddedAsync(JukerLog, jukerBefore + 2, 2)).Should().BeEquivalentTo(a.V4, b.V6);

        // E o que a entrada escreve no log do contêiner conta a queda, sem dizer quem era o cliente
        var log = "";
        var logged = await BarPackage.WaitUntilAsync(
            async () => (log = await SharedEntry.ComposeAsync(shared.Entry, Cancellation, "logs", "--no-log-prefix", "caddy")).Contains("502", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10),
            Cancellation);
        logged.Should().BeTrue("a queda do Juker precisa aparecer no log:\n{0}", log);
        string[] addresses = [a.V4, a.V6, b.V4, b.V6];
        addresses.Should().OnlyContain(address => !EdgeTests.Mentions(log, address), "o log diz:\n{0}", log);

        // E não há nenhum outro registro
        var files = await SharedEntry.ExecAsync(shared.Entry, "caddy", "find /registros -type f", Cancellation);
        files.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().BeEquivalentTo(JukerLog, SampleLog);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task App_de_exemplo_nao_alcanca_o_Juker_nem_o_banco_dele()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // Dado que, do app de exemplo, a entrada responde: a prova funciona
        var entry = (await shared.EntryAddressesAsync(Cancellation)).ToList();
        var reachable = new List<string>();
        foreach (var address in entry)
        {
            if (await ConnectsAsync(shared.Sample, "exemplo", address, 443))
            {
                reachable.Add(address);
            }
        }

        reachable.Should().NotBeEmpty("a entrada e o app de exemplo estão na mesma rede");

        // Então nenhum endereço do Juker, do banco ou do Caddy do pacote responde a ele
        (string Service, int Port)[] targets = [("juker", 8080), ("postgres", 5432), ("caddy", 443)];
        foreach (var (service, port) in targets)
        {
            foreach (var address in await shared.JukerAddressesAsync(service, Cancellation))
            {
                (await ConnectsAsync(shared.Sample, "exemplo", address, port)).Should().BeFalse("o {0} em {1} é só do Juker", service, address);
            }
        }

        foreach (var name in (string[])["juker", "postgres"])
        {
            (await SharedEntry.ExecAsync(shared.Sample, "exemplo", $"nslookup {name}", Cancellation)).ExitCode.Should().NotBe(0, "nem o nome {0} ele conhece", name);
        }

        // E o caminho certo existe: a entrada alcança o Juker, que alcança o banco. Ela mesma não alcança o banco
        (await SharedEntry.ExecAsync(shared.Entry, "caddy", "wget -q -T 10 -O /dev/null http://juker:8080/health/ready", Cancellation))
            .ExitCode.Should().Be(0, "o Juker está pronto, com o banco");
        foreach (var address in await shared.JukerAddressesAsync("postgres", Cancellation))
        {
            (await ConnectsAsync(shared.Juker, "caddy", address, 5432)).Should().BeTrue("dentro do pacote, o banco responde em {0}", address);
            (await ConnectsAsync(shared.Entry, "caddy", address, 5432)).Should().BeFalse("a entrada não fala com o banco");
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task De_dentro_da_entrada_nao_se_acha_o_env_nem_as_copias_de_nenhum_app()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var password = shared.PreparedEnv.Single(line => line.StartsWith("JUKER_DB_PASSWORD=", StringComparison.Ordinal)).Split('=')[1];

        // O nome do site, que está lá, prova que a busca funciona
        (await FilesWithAsync(SharedEntry.JukerSite)).Should().Contain(file => file.EndsWith("/juker.caddy", StringComparison.Ordinal));
        foreach (var secret in (string[])[password, SharedEntry.BackupSecret, SharedEntry.SampleSecret])
        {
            (await FilesWithAsync(secret)).Should().BeEmpty("o segredo de um app nunca entra na entrada");
        }

        // E só a pasta dela é montada
        var mounted = await shared.InspectAsync(
            shared.Entry, "caddy", "{{range .Mounts}}{{if eq .Type \"bind\"}}{{println .Source}}{{end}}{{end}}", Cancellation);
        mounted.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().NotBeEmpty().And.OnlyContain(
            source => source == shared.Entry || source.StartsWith($"{shared.Entry}/", StringComparison.Ordinal));

        async Task<string[]> FilesWithAsync(string text) =>
            (await SharedEntry.ExecAsync(
                shared.Entry,
                "caddy",
                $"find / \\( -path /proc -o -path /sys -o -path /dev \\) -prune -o -type f -exec grep -lF '{text}' {{}} + 2> /dev/null",
                Cancellation)).Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task Com_o_Juker_derrubado_e_posto_no_ar_de_novo_o_site_volta_sem_mexer_na_entrada()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var before = await RunOfEntryAsync();

        await SharedEntry.ComposeAsync(shared.Juker, Cancellation, "down", "--timeout", "5");
        (await shared.GetAsync(shared.PhoneA, shared.PhoneA.V4, SampleHome, Cancellation)).Status.Should().Be(200, "o outro site continua no ar");
        await SharedEntry.ComposeAsync(shared.Juker, Cancellation, "up", "--detach");

        await shared.ShouldOpenAsync(Cancellation);
        (await RunOfEntryAsync()).Should().Be(before, "ninguém mexeu na entrada");

        Task<string> RunOfEntryAsync() =>
            shared.InspectAsync(shared.Entry, "caddy", "{{.Id}} {{.State.StartedAt}} {{.RestartCount}}", Cancellation);
    }

    private static async Task<bool> ConnectsAsync(string folder, string service, string address, int port) =>
        (await SharedEntry.ExecAsync(folder, service, $"nc -w 2 {address} {port} < /dev/null", Cancellation)).ExitCode == 0;

    // Sem o arquivo, nenhum acesso.
    private async Task<string[]> AccessesAsync(string file) =>
        (await SharedEntry.ExecAsync(shared.Entry, "caddy", $"cat {file} 2> /dev/null", Cancellation)).Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    // Os endereços das linhas que um registro ganhou. Cada uma tem também a hora e a porta.
    private async Task<List<string>> AddedAsync(string file, int before, int expected)
    {
        string[] lines = [];
        await BarPackage.WaitUntilAsync(
            async () => (lines = await AccessesAsync(file)).Length >= before + expected, TimeSpan.FromSeconds(10), Cancellation);
        return [.. lines.Skip(before).Select(AddressOf)];
    }

    private static string AddressOf(string line)
    {
        using var access = JsonDocument.Parse(line);
        access.RootElement.TryGetProperty("ts", out _).Should().BeTrue("a linha tem a hora: {0}", line);
        var request = access.RootElement.GetProperty("request");
        request.GetProperty("remote_port").GetString().Should().MatchRegex(@"^\d+$");
        return request.GetProperty("remote_ip").GetString()!;
    }
}
