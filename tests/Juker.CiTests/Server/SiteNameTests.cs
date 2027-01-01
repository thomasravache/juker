using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>O nome que o <c>preparar.sh servidor</c> aceita para o site, com a pasta do Juker ao lado da entrada.</summary>
[Trait("Category", "Unit")]
public sealed class SiteNameTests
{
    private const string BadAddress = "Digite só o nome do site, como juker.meubar.com.br. Número de IP não serve: o YouTube recusa vídeos.";

    // As pastas como o preparar-servidor.sh as deixa. O .env e as cópias de quem usa o pacote nesta máquina não vão junto.
    private const string Arrange = """
        rm -r /srv/apps/juker && mkdir /srv/apps/juker
        tar -C /codigo/deploy --exclude=./.env --exclude=./copias --exclude=./.versao-anterior -c . | tar -C /srv/apps/juker -x
        cp -r /srv/apps/juker/entrada/. /srv/apps/entrada/
        echo 'nao|sim|10.213.9.0/24|fd00:6a75:9::/64' > /falso/estado/redes/entrada-juker
        """;

    [Theory]
    [InlineData("meubar.com.br", "meubar.com.br")]
    [InlineData("juker.meubar.com.br", "juker.meubar.com.br")]
    [InlineData(" Meu-Bar.Exemplo.org ", "meu-bar.exemplo.org")]
    [Trait("Spec", "SPEC-0059:UT-02")]
    public async Task Nome_de_site_entra_no_env_e_na_entrada(string typed, string name)
    {
        var run = await PrepareAsync(typed);

        run.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", run.Screen);
        run.After.Split('\n').Should().Contain([$"JUKER_PUBLIC_URL=https://{name}", "JUKER_DOMAIN=localhost"]);
        run.After.Should().Contain($"juker.caddy:{name}", "o arquivo do site na entrada começa pelo nome dele");
    }

    [Theory]
    [InlineData("203.0.113.10")]
    [InlineData("https://meubar.com.br")]
    [InlineData("meu bar.com.br")]
    [InlineData("")]
    [Trait("Spec", "SPEC-0059:UT-02")]
    public async Task O_que_nao_e_nome_de_site_e_recusado_e_nada_muda(string typed)
    {
        var run = await PrepareAsync(typed);

        run.Error.Should().Contain(BadAddress);
        run.ExitCode.Should().Be(1);
        run.Changed.Trim().Should().BeEmpty("a recusa não deixa .env nem site pela metade");
    }

    private static Task<FakeServerRun> PrepareAsync(string typed)
    {
        Directory.Exists(RepositoryPaths.Combine("deploy", "entrada")).Should().BeTrue("o site entra no Caddy comum, que é a pasta deploy/entrada");

        return FakeServerRun.RunAsync(
            Arrange,
            $"printf '%s\\n' '{typed}' 'bar@exemplo.com' | /srv/apps/juker/preparar.sh servidor",
            """
            cat /srv/apps/juker/.env 2> /dev/null || true
            cd /srv/apps/entrada/sites && grep -m 1 -E '^[a-z0-9]' juker.caddy /dev/null || true
            """);
    }
}
