using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>O roteiro de quem cuida do servidor, <c>docs/operations.md</c>.</summary>
[Trait("Category", "Unit")]
public sealed partial class OperationsGuideTests
{
    private const string PackageFolder = "/opt/juker/deploy/";

    private static readonly string[] Titles =
    [
        "Quem faz o quê", "Servidor", "Domínio", "Primeira publicação", "Bar, equipe e catálogo", "Verificação de fora",
        "Atualizar e voltar", "Cópias e restauração", "Perdi o servidor", "Trocar segredos", "Registro de acesso", "Todo mês",
    ];

    // As linhas A, B e C da spec
    private static readonly string[] Commands =
    [
        """
        sed "s|COLE_AQUI_A_CHAVE_PUBLICA|$(cat ~/.ssh/id_ed25519.pub)|" deploy/servidor/cloud-init.yaml
        """,
        """
        docker compose exec postgres psql -U juker -d juker -c '\password juker'
        """,
        """
        docker compose exec -T caddy sh -c 'zcat /registros/*.gz; cat /registros/acesso.log' | grep '"ts":"2030-01-02T00:'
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

        // Então ele tem os 12 títulos, na ordem, e as linhas A, B e C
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

    // O nome sozinho, no meio de uma frase, vale para as duas pastas.
    private static bool Exists(string script)
    {
        string[] prefixes = [PackageFolder, "./", "deploy/"];
        var name = prefixes.Aggregate(script, (rest, prefix) => rest.StartsWith(prefix, StringComparison.Ordinal) ? rest[prefix.Length..] : rest);
        return File.Exists(RepositoryPaths.Combine("deploy", name))
            || (string.Equals(name, script, StringComparison.Ordinal) && File.Exists(RepositoryPaths.Combine("deploy", "servidor", name)));
    }

    [GeneratedRegex(@"[\w./-]+\.sh\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Script();
}
