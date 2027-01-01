using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>compose.yaml</c> como o Docker o entende, sem subir nada.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
public sealed partial class ComposeFileTests
{
    private const string Image = "juker:20261224-213000";

    private static readonly string[] Required = ["JUKER_DOMAIN", "JUKER_CONTACT", "JUKER_DB_PASSWORD", "JUKER_IMAGE"];

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-01")]
    public async Task Sem_uma_obrigatoria_o_compose_para_com_o_nome_dela_e_o_script_a_rodar()
    {
        using var folder = new PackageFolder();

        // Dado um .env completo, então o Compose lê tudo
        FillRequired(folder);
        var complete = await ConfigAsync(folder);
        complete.ExitCode.Should().Be(0, "com as quatro obrigatórias não falta nada: {0}", complete.Error);

        foreach (var name in Required)
        {
            // Quando uma obrigatória fica vazia ou sai do arquivo, então ele para, com o nome dela e o que rodar
            var script = name is "JUKER_IMAGE" ? "./atualizar.sh" : "./preparar.sh";
            FillRequired(folder);
            folder.SetVariable(name, "");
            ShouldAskFor(await ConfigAsync(folder), name, script);

            await File.WriteAllLinesAsync(
                folder.EnvFile,
                (await File.ReadAllLinesAsync(folder.EnvFile, TestContext.Current.CancellationToken))
                    .Where(line => !line.StartsWith($"{name}=", StringComparison.Ordinal)),
                TestContext.Current.CancellationToken);
            ShouldAskFor(await ConfigAsync(folder), name, script);
        }

        // E sem o arquivo, ele cita uma das quatro
        File.Delete(folder.EnvFile);
        var missing = await ConfigAsync(folder);
        missing.ExitCode.Should().NotBe(0);
        Required.Should().Contain(name => missing.Error.Contains(name), "a tela mostrou:\n{0}", missing.Error);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-02")]
    public async Task So_o_Caddy_tem_portas_e_os_tres_servicos_voltam_sozinhos_com_log_limitado()
    {
        using var folder = new PackageFolder();
        using var document = await PreparedConfigAsync(folder);
        document.RootElement.GetProperty("name").GetString().Should().Be(folder.Project, "o teste nunca mexe no projeto juker de verdade");
        var services = document.RootElement.GetProperty("services");
        services.EnumerateObject().Select(service => service.Name).Should().BeEquivalentTo("juker", "postgres", "caddy");

        // Só o Caddy tem portas: sem UDP, porque o HTTP/3 fica de fora
        Ports(services.GetProperty("juker")).Should().BeEmpty();
        Ports(services.GetProperty("postgres")).Should().BeEmpty();
        Ports(services.GetProperty("caddy")).Should().BeEquivalentTo("80:80/tcp", "443:443/tcp");

        // E os três voltam sozinhos, com log de no máximo 30 MB, na rede própria
        foreach (var service in services.EnumerateObject())
        {
            service.Value.GetProperty("restart").GetString().Should().Be("unless-stopped", "serviço {0}", service.Name);
            var logging = service.Value.GetProperty("logging");
            logging.GetProperty("driver").GetString().Should().Be("json-file", "serviço {0}", service.Name);
            logging.GetProperty("options").GetProperty("max-size").GetString().Should().Be("10m", "serviço {0}", service.Name);
            logging.GetProperty("options").GetProperty("max-file").GetString().Should().Be("3", "serviço {0}", service.Name);
            service.Value.TryGetProperty("network_mode", out _).Should().BeFalse("o {0} fica só na rede do pacote", service.Name);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-02")]
    public async Task Imagens_e_volumes_sao_os_da_spec_e_o_Juker_espera_o_Postgres_saudavel()
    {
        using var folder = new PackageFolder();
        using var document = await PreparedConfigAsync(folder);
        var services = document.RootElement.GetProperty("services");
        var juker = services.GetProperty("juker");
        var postgres = services.GetProperty("postgres");
        var caddy = services.GetProperty("caddy");

        // Cada volume está onde o serviço guarda os dados
        juker.TryGetProperty("volumes", out _).Should().BeFalse("o Juker não guarda nada no contêiner");
        Volumes(postgres).Should().Equal("banco:/var/lib/postgresql");
        Volumes(caddy).Should().BeEquivalentTo("caddy-dados:/data", "caddy-config:/config", "registros:/registros");

        // E as imagens são as da tabela, com o Caddy fixado
        juker.GetProperty("image").GetString().Should().Be(Image);
        juker.GetProperty("pull_policy").GetString().Should().Be("never");
        postgres.GetProperty("image").GetString().Should().Be("postgres:18");
        caddy.GetProperty("image").GetString().Should().MatchRegex(PinnedCaddy());

        // E o Juker espera o Postgres, que responde se está saudável por TCP
        juker.GetProperty("depends_on").GetProperty("postgres").GetProperty("condition").GetString().Should().Be("service_healthy");
        string.Join(' ', postgres.GetProperty("healthcheck").GetProperty("test").EnumerateArray().Select(part => part.GetString()))
            .Should().Contain("pg_isready -h 127.0.0.1 -U juker");
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-02")]
    public async Task Rede_tem_IPv6_e_o_Juker_confia_nas_duas_sub_redes_dela()
    {
        using var folder = new PackageFolder();
        using var document = await PreparedConfigAsync(folder);

        // A rede tem IPv6 e as duas sub-redes de quem o Juker aceita o endereço do cliente
        var network = document.RootElement.GetProperty("networks").EnumerateObject().Should().ContainSingle().Subject.Value;
        network.GetProperty("enable_ipv6").GetBoolean().Should().BeTrue();
        var subnets = network.GetProperty("ipam").GetProperty("config").EnumerateArray()
            .Select(subnet => subnet.GetProperty("subnet").GetString())
            .ToList();
        subnets.Should().BeEquivalentTo("172.30.0.0/24", "fd00:6a75::/64");
        var environment = document.RootElement.GetProperty("services").GetProperty("juker").GetProperty("environment");
        environment.GetProperty("Juker__TrustedProxies").GetString()!.Split(',').Should().BeEquivalentTo(subnets);

        // E o Juker recebe o endereço do site, o banco e a chave, que nasce vazia
        environment.GetProperty("Juker__PublicUrl").GetString().Should().Be("https://juker.meubar.com.br");
        environment.GetProperty("YouTube__ApiKey").GetString().Should().BeEmpty();
        var connection = new NpgsqlConnectionStringBuilder(environment.GetProperty("ConnectionStrings__juker").GetString());
        (connection.Host, connection.Database, connection.Username, connection.Password)
            .Should().Be(("postgres", "juker", "juker", folder.Variable("JUKER_DB_PASSWORD")));

        // E o ambiente vem da imagem
        document.RootElement.GetRawText().Should().NotContain("ASPNETCORE_ENVIRONMENT");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-03")]
    public async Task Juker_e_Postgres_tem_teto_de_memoria_e_nenhum_poder_a_mais()
    {
        using var folder = new PackageFolder();
        using var document = await PreparedConfigAsync(folder);
        var juker = document.RootElement.GetProperty("services").GetProperty("juker");
        var postgres = document.RootElement.GetProperty("services").GetProperty("postgres");

        Texts(juker, "cap_drop").Should().Equal("ALL");
        Texts(juker, "cap_add").Should().BeEmpty();
        Text(juker, "read_only").Should().Be("True", "a raiz é só de leitura");
        Texts(juker, "tmpfs").Should().ContainSingle().Which.Should().MatchRegex("^/tmp(:|$)");
        foreach (var service in (JsonElement[])[juker, postgres])
        {
            Texts(service, "security_opt").Should().ContainSingle().Which.Should().MatchRegex("^no-new-privileges([:=]true)?$");
            Text(service, "mem_limit").Should().Be("536870912", "são 512 MB");
            Text(service, "privileged").Should().BeOneOf("", "False");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task Entrada_usa_o_mesmo_Caddy_do_pacote_so_abre_as_portas_80_e_443_e_so_enxerga_a_propria_pasta()
    {
        using var folder = new PackageFolder();
        var entry = Path.Combine(folder.Deploy, "entrada");
        File.Exists(Path.Combine(entry, "compose.yaml")).Should().BeTrue("o Caddy comum é o deploy/entrada/compose.yaml");
        using var package = await PreparedConfigAsync(folder);

        // Dado a entrada sem nenhuma variável, como o preparar-servidor.sh a sobe
        var config = await ChildProcess.RunAsync(
            "docker", ["compose", "config", "--format", "json"], entry, TestContext.Current.CancellationToken);
        config.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", config.Screen);
        using var document = JsonDocument.Parse(config.Output);
        document.RootElement.GetProperty("name").GetString().Should().Be("entrada");
        var caddy = document.RootElement.GetProperty("services").EnumerateObject().Should().ContainSingle().Subject;
        caddy.Name.Should().Be("caddy", "é o nome que o roteiro usa");

        // Então ela é o mesmo Caddy, nas duas portas e em todos os endereços
        Text(caddy.Value, "image").Should().Be(
            Text(package.RootElement.GetProperty("services").GetProperty("caddy"), "image"), "as duas mudam juntas");
        Ports(caddy.Value).Should().BeEquivalentTo("80:80/tcp", "443:443/tcp");
        caddy.Value.GetProperty("ports").EnumerateArray().Select(port => Text(port, "host_ip")).Should().OnlyContain(address => address.Length == 0);
        Text(caddy.Value, "restart").Should().Be("unless-stopped");

        // E tem só o poder de abrir portas baixas, com teto de memória
        Texts(caddy.Value, "cap_drop").Should().Equal("ALL");
        Texts(caddy.Value, "cap_add").Should().Equal("NET_BIND_SERVICE");
        Texts(caddy.Value, "security_opt").Should().ContainSingle().Which.Should().MatchRegex("^no-new-privileges([:=]true)?$");
        Text(caddy.Value, "mem_limit").Should().Be("268435456", "são 256 MB");
        Text(caddy.Value, "privileged").Should().BeOneOf("", "False");

        // E nada de fora da pasta dela entra
        var sources = caddy.Value.GetProperty("volumes").EnumerateArray()
            .Where(volume => Text(volume, "type") is "bind")
            .Select(volume => Path.GetFullPath(Text(volume, "source")))
            .ToList();
        sources.Should().NotBeEmpty().And.OnlyContain(
            source => source == entry || source.StartsWith($"{entry}/", StringComparison.Ordinal), "a pasta de um app nunca é montada na entrada");
        Volumes(caddy.Value).Should().Contain(volume => volume.EndsWith(":/registros", StringComparison.Ordinal), "os registros ficam num volume dela");

        // E a rede dela, por onde chega quem vem de fora, tem IPv6
        document.RootElement.GetProperty("networks").GetProperty("default").GetProperty("enable_ipv6").GetBoolean().Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public async Task No_servidor_so_o_Juker_entra_na_rede_da_entrada_e_acredita_no_endereco_que_vem_dela()
    {
        using var folder = new PackageFolder();
        File.Exists(Path.Combine(folder.Deploy, "compose.servidor.yaml")).Should().BeTrue("é o que põe o Juker na rede da entrada");
        using var outside = await PreparedConfigAsync(folder);
        outside.RootElement.GetRawText().Should().NotContain("entrada-juker", "fora do servidor, o pacote continua como era");

        // Dado o .env do servidor: o que o preparar.sh deixa em COMPOSE_FILE, e qualquer variável a mais que ele peça
        folder.SetVariable("COMPOSE_FILE", "compose.yaml:compose.servidor.yaml");
        foreach (var name in RequiredVariable().Matches(await File.ReadAllTextAsync(
            Path.Combine(folder.Deploy, "compose.servidor.yaml"), TestContext.Current.CancellationToken)).Select(match => match.Groups["name"].Value))
        {
            if (string.IsNullOrEmpty(folder.Variable(name)))
            {
                folder.SetVariable(name, "192.0.2.0/24");
            }
        }

        var config = await ConfigAsync(folder);
        config.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", config.Error);
        using var server = JsonDocument.Parse(config.Output);
        var services = server.RootElement.GetProperty("services");

        // Então a rede é a que o preparar-servidor.sh criou, e só o Juker está nela
        var entry = server.RootElement.GetProperty("networks").EnumerateObject()
            .Should().ContainSingle(network => Text(network.Value, "name") == "entrada-juker").Subject;
        Text(entry.Value, "external").Should().Be("True", "a rede sobrevive ao docker compose down do Juker");
        services.GetProperty("juker").GetProperty("networks").EnumerateObject().Select(network => network.Name)
            .Should().BeEquivalentTo("default", entry.Name);
        foreach (var other in (string[])["postgres", "caddy"])
        {
            services.GetProperty(other).GetProperty("networks").EnumerateObject().Select(network => network.Name).Should().Equal("default");
        }

        // E ele continua a acreditar também na rede do pacote
        var before = Proxies(outside);
        Proxies(server).Should().Contain(before).And.HaveCountGreaterThan(before.Length);

        static string[] Proxies(JsonDocument config) => Text(
            config.RootElement.GetProperty("services").GetProperty("juker").GetProperty("environment"), "Juker__TrustedProxies").Split(',');
    }

    // O que o Compose entende do .env do preparar.sh, com uma imagem.
    private static async Task<JsonDocument> PreparedConfigAsync(PackageFolder folder)
    {
        var preparation = await folder.PrepareAsync(" Juker.MeuBar.com.br ", PackageFolder.Contact, TestContext.Current.CancellationToken);
        preparation.ExitCode.Should().Be(0, "o preparar.sh precisa criar o .env. Tela:\n{0}", preparation.Screen);
        folder.SetVariable("JUKER_IMAGE", Image);

        var config = await ConfigAsync(folder);
        config.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", config.Error);
        return JsonDocument.Parse(config.Output);
    }

    private static void FillRequired(PackageFolder folder)
    {
        folder.SetVariable("JUKER_DOMAIN", "juker.meubar.com.br");
        folder.SetVariable("JUKER_CONTACT", $"'{PackageFolder.Contact}'");
        folder.SetVariable("JUKER_DB_PASSWORD", "ficticia");
        folder.SetVariable("JUKER_IMAGE", Image);
    }

    private static Task<ScriptResult> ConfigAsync(PackageFolder folder) =>
        folder.ComposeAsync(["config", "--format", "json"], TestContext.Current.CancellationToken);

    private static void ShouldAskFor(ScriptResult result, string name, string script)
    {
        result.ExitCode.Should().NotBe(0, "falta {0}", name);
        result.Error.Should().Contain(name).And.Contain(script);
    }

    private static string[] Ports(JsonElement service) => service.TryGetProperty("ports", out var ports)
        ? [.. ports.EnumerateArray().Select(port => $"{port.GetProperty("published")}:{port.GetProperty("target")}/{port.GetProperty("protocol")}")]
        : [];

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : "";

    private static string[] Texts(JsonElement element, string name) =>
        element.TryGetProperty(name, out var values) ? [.. values.EnumerateArray().Select(value => value.ToString())] : [];

    // Só os volumes com nome: o Caddyfile entra como arquivo, do jeito que quem implementa escolher.
    private static string[] Volumes(JsonElement service) => service.TryGetProperty("volumes", out var volumes)
        ? [.. volumes.EnumerateArray()
            .Where(volume => string.Equals(volume.GetProperty("type").GetString(), "volume", StringComparison.Ordinal))
            .Select(volume => $"{volume.GetProperty("source")}:{volume.GetProperty("target")}")]
        : [];

    [GeneratedRegex(@"^caddy:2\.\d+\.\d+-alpine@sha256:[0-9a-f]{64}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PinnedCaddy();

    // ${NOME} sem valor padrão. $${NOME} é texto, não variável.
    [GeneratedRegex(@"(?<!\$)\$\{(?<name>[A-Z][A-Z0-9_]*)(:?\?[^}]*)?\}", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RequiredVariable();
}
