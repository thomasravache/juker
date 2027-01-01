using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>Os arquivos da pasta <c>deploy/</c> e o guia do bar, lidos do repositório.</summary>
[Trait("Category", "Unit")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class PackageFilesTests
{
    private static readonly string[] Variables =
    [
        "JUKER_DOMAIN", "JUKER_CONTACT", "JUKER_DB_PASSWORD", "JUKER_IMAGE", "JUKER_PUBLIC_URL", "YOUTUBE_API_KEY",
        "JUKER_ALERTS_URL",
        "JUKER_HTTP_PORT", "JUKER_HTTPS_PORT", "JUKER_SUBNET_V4", "JUKER_SUBNET_V6",
    ];

    private static readonly string[] GuideTitles =
    [
        "Abrir a casa", "Fechar a casa", "Ligar a TV pela primeira vez", "Sem som", "Sem internet", "Plano B", "Músicas novas",
        "Alguém saiu da equipe", "Para quem cuida do servidor",
    ];

    private static readonly string[] GuideCommands =
    [
        """
        "C:\Program Files\Google\Chrome\Application\chrome.exe" --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble https://juker.meubar.com.br/tv
        """,
        "google-chrome --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble https://juker.meubar.com.br/tv",
        """
        sudo docker compose exec -T juker dotnet Juker.Host.dll admin youtube-csv --source "<link da playlist>" --kind clipe --house > ~/casa.csv
        """,
        "sudo docker compose exec -T juker dotnet Juker.Host.dll admin import-catalog --file - --venue rock < ~/casa.csv",
    ];

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-01")]
    public async Task Exemplo_traz_todas_as_variaveis_sem_segredo_e_o_git_ignora_o_env_e_as_copias()
    {
        // Dado as variáveis que o compose.yaml, o Caddyfile e os dois arquivos que ele lê usam
        string[] readers = ["compose.yaml", "Caddyfile", "site.caddy", "geral.caddy"];
        readers.Should().OnlyContain(file => File.Exists(Repository("deploy", file)), "o pacote e a entrada usam o mesmo miolo do site");
        var used = readers.SelectMany(file => UsedVariables().Matches(ReadDeploy(file)))
            .Select(match => match.Groups["name"].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        used.Should().BeEquivalentTo(Variables, "são as variáveis da spec, sem faltar nem sobrar");

        // Então o exemplo traz todas
        var example = Repository("deploy", ".env.exemplo");
        File.Exists(example).Should().BeTrue("o .env.exemplo vai no repositório");
        var values = File.ReadAllLines(example)
            .Select(line => Assignment().Match(line))
            .Where(match => match.Success)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim(), StringComparer.Ordinal);
        values.Keys.Should().Contain(used);

        // E nenhum segredo preenchido
        values["JUKER_DB_PASSWORD"].Should().BeEmpty();
        values["YOUTUBE_API_KEY"].Should().BeEmpty();
        values["JUKER_ALERTS_URL"].Should().BeEmpty();

        // E o Git só esconde o que é de quem instalou
        (await IsIgnoredAsync("deploy/.env")).Should().BeTrue();
        (await IsIgnoredAsync("deploy/copias/x.dump")).Should().BeTrue();
        (await IsIgnoredAsync("deploy/.env.exemplo")).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-01")]
    public void Endereco_dos_avisos_chega_so_ao_Juker_e_o_exemplo_diz_que_ele_e_segredo()
    {
        // O serviço juker vem primeiro, e o próximo é o postgres
        var services = ReadDeploy("compose.yaml").Split("\n  postgres:\n");
        services.Should().HaveCount(2);
        AlertsAddress().Count(services[0]).Should().Be(1, "o Juker recebe o endereço do .env, vazio se ninguém o preencheu");
        services[1].Should().NotContain("JUKER_ALERTS_URL");

        var example = File.ReadAllLines(Repository("deploy", ".env.exemplo"));
        var line = Array.IndexOf(example, "JUKER_ALERTS_URL=");
        line.Should().BePositive("o exemplo traz a variável, vazia");
        example[line - 1].Should().StartWith("# ").And.Contain("segredo");
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-04")]
    public async Task Os_quatro_scripts_sao_executaveis_validos_e_nunca_apagam_volume()
    {
        var scripts = Directory.GetFiles(Repository("deploy"), "*.sh");
        scripts.Select(Path.GetFileName).Should().BeEquivalentTo("preparar.sh", "atualizar.sh", "copia.sh", "restaurar.sh");

        foreach (var script in scripts)
        {
            var name = Path.GetFileName(script);
            File.GetUnixFileMode(script).Should().HaveFlag(UnixFileMode.UserExecute, "o {0} é chamado por ./{0}", name);

            var syntax = await ChildProcess.RunAsync("bash", ["-n", script], RepositoryPaths.Root, TestContext.Current.CancellationToken);
            syntax.ExitCode.Should().Be(0, "o {0} precisa ser Bash válido: {1}", name, syntax.Error);

            (await File.ReadAllTextAsync(script, TestContext.Current.CancellationToken)).Should()
                .NotContain("down -v").And.NotContain("--volumes").And.NotContain("volume rm").And.NotContain("prune");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-05")]
    public void Guia_do_bar_cabe_em_90_linhas_e_tem_os_titulos_os_comandos_e_o_plano_B()
    {
        var guide = Repository("docs", "piloto.md");
        File.Exists(guide).Should().BeTrue("o guia do bar é o docs/piloto.md");

        var lines = File.ReadAllLines(guide);
        lines.Should().HaveCountLessThanOrEqualTo(90);
        lines.Where(line => line.StartsWith('#')).Select(line => line.TrimStart('#').Trim()).Should().Contain(GuideTitles);
        lines.Select(line => line.Trim()).Should().Contain(GuideCommands);
        string.Join('\n', lines).Should().Contain("/srv/apps/juker").And.NotContain("/opt/juker");
        string.Join('\n', lines).Should().Contain("caiu tudo: toque no celular do bar a playlist que já está baixada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-05")]
    public void Guia_do_bar_diz_o_que_fazer_se_faltou_luz_durante_a_restauracao()
    {
        var lines = File.ReadAllLines(Repository("docs", "piloto.md"));

        // Duas specs acrescentam uma linha cada, e o limite é 90
        lines.Should().HaveCountLessThanOrEqualTo(85, "o guia nasce com espaço para as próximas specs");

        // A orientação cabe em até três linhas seguidas: a falta de luz, a restauração e o comando
        Enumerable.Range(0, lines.Length).Select(start => string.Join('\n', lines.Skip(start).Take(3)))
            .Any(passage => PowerCut().IsMatch(passage)
                && passage.Contains("restaura", StringComparison.OrdinalIgnoreCase)
                && passage.Contains("`sudo docker compose up -d`", StringComparison.Ordinal))
            .Should().BeTrue("com a luz de volta, o Juker parado pela restauração não liga sozinho: o guia manda rodar o comando");
    }

    private static string Repository(params string[] parts) => RepositoryPaths.Combine(parts);

    private static string ReadDeploy(string file) => File.ReadAllText(Repository("deploy", file));

    private static async Task<bool> IsIgnoredAsync(string path)
    {
        var result = await ChildProcess.RunAsync(
            "git", ["check-ignore", "--no-index", "--quiet", path], RepositoryPaths.Root, TestContext.Current.CancellationToken);
        result.ExitCode.Should().BeOneOf([0, 1], "o git precisa responder se ignora {0}: {1}", path, result.Error);
        return result.ExitCode == 0;
    }

    // ${NOME} e ${NOME:?texto} no compose.yaml; {$NOME} no Caddyfile. $${NOME} no compose.yaml é texto, não variável.
    [GeneratedRegex(@"(?<!\$)(\$\{|\{\$)(?<name>[A-Z][A-Z0-9_]*)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UsedVariables();

    [GeneratedRegex(
        """^\s+Alerts__WebhookUrl:\s*"?\$\{JUKER_ALERTS_URL:-\}"?\s*$""", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AlertsAddress();

    [GeneratedRegex(@"\bluz\b|\benergia\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PowerCut();

    [GeneratedRegex("^(?<name>[A-Z][A-Z0-9_]*)=(?<value>.*)$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Assignment();
}
