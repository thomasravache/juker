using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>O roteiro de quem cuida do servidor, <c>docs/operations.md</c>.</summary>
[Trait("Category", "Unit")]
public sealed partial class OperationsGuideTests
{
    private const string PackageFolder = "/srv/apps/juker/";

    private static readonly string[] Titles =
    [
        "Quem faz o quê", "Servidor", "Domínio", "Primeira publicação", "Bar, equipe e catálogo", "Verificação de fora",
        "Atualizar e voltar", "Cópias e restauração", "Perdi o servidor", "Trocar segredos", "Registro de acesso", "Todo mês",
    ];

    // Os quatro da SPEC-0059. "Todo mês" e "Domínio" já existiam, e estão também na lista de cima
    private static readonly string[] ServerTitles = ["Proteger o acesso", "Trocar o Ubuntu", "Todo mês", "Domínio"];

    // As linhas B e C da SPEC-0006, com sudo. O registro de acesso agora é da entrada: a linha C roda em /srv/apps/entrada
    private static readonly string[] Commands =
    [
        """
        sudo docker compose exec postgres psql -U juker -d juker -c '\password juker'
        """,
        """
        sudo docker compose exec -T caddy sh -c 'zcat /registros/juker/*.gz; cat /registros/juker/acesso.log' | grep '"ts":"2030-01-02T00:'
        """,
    ];

    [Fact]
    [Trait("Spec", "SPEC-0006:UT-02")]
    public void Roteiro_tem_os_titulos_em_ordem_os_comandos_exatos_e_so_scripts_que_existem()
    {
        // Dado o roteiro
        var path = RepositoryPaths.Combine("docs", "operations.md");
        File.Exists(path).Should().BeTrue("o roteiro é o docs/operations.md");
        var guide = File.ReadAllText(path);
        var lines = guide.Split('\n');

        // Então ele tem os 12 títulos, na ordem, e as linhas B e C
        lines.Where(line => line.StartsWith('#')).Select(line => line.TrimStart('#').Trim()).Where(title => Titles.Contains(title, StringComparer.Ordinal))
            .Should().Equal(Titles);
        lines.Select(line => line.Trim()).Should().Contain(Commands);

        // E atualiza o Postgres, sem nenhum comando que mostra segredo
        guide.Should().Contain("docker compose pull postgres")
            .And.NotContainAny("docker compose config", "docker inspect", "cat .env");

        // E todo script citado existe
        var scripts = Script().Matches(guide).Select(match => match.Value).Distinct(StringComparer.Ordinal).ToList();
        scripts.Should().NotBeEmpty();
        scripts.Where(script => !Exists(script)).Should().BeEmpty("a pessoa roda o que o roteiro manda");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public void Comandos_do_servidor_usam_a_pasta_nova_e_sudo_e_o_cloud_init_saiu_do_roteiro()
    {
        var guide = ReadGuide();

        guide.Should().NotContain("/opt/juker").And.NotContain("cloud-init");
        guide.Should().Contain("/srv/apps/juker").And.Contain("/srv/apps/entrada");
        WithoutSudo().Matches(guide).Select(match => match.Value).Should().BeEmpty("no servidor, só o root fala com o Docker");
        guide.Should().Contain("preparar.sh servidor", "é o que põe o site na entrada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-02")]
    public void Roteiro_ensina_a_proteger_trocar_o_Ubuntu_revisar_e_ligar_o_dominio_com_a_conferencia_e_a_volta()
    {
        var guide = ReadGuide();

        foreach (var title in ServerTitles)
        {
            var section = Section(guide, title);
            section.Should().MatchRegex("(?i)confer|confir|confira", "'{0}' diz como conferir", title);
            section.Should().MatchRegex("(?i)volt|desfaz", "'{0}' diz como voltar", title);
        }

        Section(guide, "Proteger o acesso").Should().Contain("ssh-add -t 1h").And.Contain("conferir-servidor.sh");
        Section(guide, "Trocar o Ubuntu").Should().Contain("22.04").And.Contain("24.04");
        Section(guide, "Todo mês").Should().Contain("sudo /srv/apps/juker/servidor/preparar-servidor.sh")
            .And.Contain("sudo /srv/apps/juker/servidor/conferir-servidor.sh");
        Section(guide, "Domínio").Should().Contain("Registro.br").And.Contain("duas etapas");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Roteiro_ensina_a_ligar_a_publicacao_no_GitHub_no_computador_e_no_servidor()
    {
        var section = Section(ReadGuide(), "Ligar a publicação");

        // No GitHub: o ambiente só da main, com os segredos e o site, a imagem publicada e aberta ao público, e a main protegida
        section.Should().ContainAll("producao", "PUBLICAR_CHAVE", "PUBLICAR_SERVIDOR", "PUBLICAR_KNOWN_HOSTS", "PUBLICAR_SITE", "PUBLISH_IMAGE");
        section.Should().MatchRegex("(?i)pacote").And.MatchRegex("(?i)p[úu]blico").And.MatchRegex("(?i)proteção da `?main`?");

        // No computador: o gh do repositório oficial, o programa do root e a chave de assinar, com a segunda via no cofre
        section.Should().Contain("cli.github.com").And.Contain("sudo install -m 755 deploy/servidor/publicar.sh /usr/local/bin/publicar");
        section.Should().Contain("publicar criar-chave").And.MatchRegex("(?i)segunda via").And.MatchRegex("(?i)cofre");

        // No servidor: o passo que põe o porteiro. E como conferir e como desligar tudo
        section.Should().Contain("preparar-servidor.sh").And.Contain("authorized_keys");
        section.Should().MatchRegex("(?i)confer|confir|confira").And.MatchRegex("(?i)deslig");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Chave_do_GitHub_vai_de_um_arquivo_para_o_segredo_sem_aparecer_e_o_arquivo_e_apagado()
    {
        // Dados os comandos do título, na ordem
        var commands = Section(ReadGuide(), "Ligar a publicação").Split('\n').Select(line => line.Trim()).ToList();

        // Então a chave entra pela entrada do gh, no ambiente certo: num argumento, ela ficaria no histórico
        var send = commands.FindIndex(line => SendKey().IsMatch(line));
        send.Should().BePositive("o roteiro tem 'gh secret set PUBLICAR_CHAVE --env producao ... < arquivo'");
        var file = SendKey().Match(commands[send]).Groups["file"].Value;
        commands[send].Should().Contain("producao").And.NotMatchRegex(@"(^|\s)(-b|--body)\b");

        // E o arquivo nasce antes e some depois, sem ninguém o mostrar
        commands.FindIndex(line => line.Contains("ssh-keygen", StringComparison.Ordinal) && line.Contains(file, StringComparison.Ordinal))
            .Should().BeInRange(0, send);
        commands.FindLastIndex(line => Delete().IsMatch(line) && line.Contains(file, StringComparison.Ordinal)).Should().BeGreaterThan(send);
        commands.Should().NotContain(line => Show().IsMatch(line) && line.EndsWith(file, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-06")]
    public void Roteiro_ensina_a_publicar_a_voltar_e_o_que_fazer_quando_algo_falha()
    {
        var guide = ReadGuide();
        var section = Section(guide, "Publicar e voltar");

        section.Should().ContainAll("publicar juker", "publicar atualizar", "voltar", "situacao");
        section.Should().Contain("sudo publicar-app juker voltar", "sem o GitHub, ainda dá para voltar");
        section.Should().MatchRegex("(?i)bar fechado").And.MatchRegex("(?i)luz.*publi|publi.*luz");

        // E o roteiro não manda mais esperar por isto
        guide.Should().NotContain("SPEC-0060").And.NotContain("não consegue gravar na pasta do servidor");
    }

    private static string ReadGuide() => File.ReadAllText(RepositoryPaths.Combine("docs", "operations.md"));

    // Do título até o próximo do mesmo nível.
    private static string Section(string guide, string title)
    {
        var start = guide.IndexOf($"\n## {title}\n", StringComparison.Ordinal);
        start.Should().BePositive("o roteiro tem o título '{0}'", title);
        var end = guide.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return end < 0 ? guide[start..] : guide[start..end];
    }

    // O nome sozinho, no meio de uma frase, vale para as duas pastas.
    private static bool Exists(string script)
    {
        string[] prefixes = [PackageFolder, "./", "deploy/"];
        var name = prefixes.Aggregate(script, (rest, prefix) => rest.StartsWith(prefix, StringComparison.Ordinal) ? rest[prefix.Length..] : rest);
        return File.Exists(RepositoryPaths.Combine("deploy", name))
            || (string.Equals(name, script, StringComparison.Ordinal) && File.Exists(RepositoryPaths.Combine("deploy", "servidor", name)));
    }

    [GeneratedRegex(@"gh secret set PUBLICAR_CHAVE\b.*<\s*(?<file>[^\s`]+)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SendKey();

    [GeneratedRegex(@"\b(rm|shred)\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Delete();

    [GeneratedRegex(@"\b(cat|less|nano|more|xclip|wl-copy)\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Show();

    [GeneratedRegex(@"[\w./-]+\.sh\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Script();

    [GeneratedRegex(@"(?<!sudo )docker compose \w+.*", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WithoutSudo();
}
