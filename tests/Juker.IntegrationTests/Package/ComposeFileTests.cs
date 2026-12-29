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

    // Só os volumes com nome: o Caddyfile entra como arquivo, do jeito que quem implementa escolher.
    private static string[] Volumes(JsonElement service) => service.TryGetProperty("volumes", out var volumes)
        ? [.. volumes.EnumerateArray()
            .Where(volume => string.Equals(volume.GetProperty("type").GetString(), "volume", StringComparison.Ordinal))
            .Select(volume => $"{volume.GetProperty("source")}:{volume.GetProperty("target")}")]
        : [];

    [GeneratedRegex(@"^caddy:2\.\d+\.\d+-alpine@sha256:[0-9a-f]{64}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PinnedCaddy();
}
