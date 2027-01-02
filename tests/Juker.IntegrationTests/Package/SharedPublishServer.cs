using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O servidor que já publica, montado uma vez para todas as classes da coleção, pelo caminho da pessoa: o <c>preparar-servidor.sh</c>,
/// o <c>preparar.sh servidor</c> e a publicação da <c>v1.0.0</c>. O Juker é um programa pequeno, que responde com a versão dele; o
/// resto do pacote é o de verdade, com o banco. Atrás da mesma entrada há um segundo site.
/// Monta no primeiro teste, para a falha sair como asserção.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class SharedPublishServer : IAsyncLifetime
{
    /// <summary>Um segredo do <c>.env</c>, além da senha do banco, que o <c>docker compose config</c> mostraria.</summary>
    internal const string Secret = "segredo-do-aviso";

    internal const string First = "v1.0.0";

    private PublishServer? _server;
    private Task? _setup;

    /// <summary>A senha do banco, sorteada pelo <c>preparar.sh</c>.</summary>
    internal string DatabasePassword { get; private set; } = "";

    internal PublishServer Server => _server!;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }

    /// <summary>A <c>v1.0.0</c> no ar, sem nenhuma anterior, como todo teste começa, mesmo que o de antes tenha falhado no meio.</summary>
    internal async Task<PublishServer> OnAirAsync(CancellationToken cancellationToken)
    {
        await (_setup ??= SetUpAsync());
        await Server.ShellAsync($"repor {First}", cancellationToken);
        await ShouldBeOnAirAsync(First, cancellationToken);
        return Server;
    }

    /// <summary>O servidor preparado, sem nenhuma versão publicada.</summary>
    internal async Task<PublishServer> EmptyAsync(CancellationToken cancellationToken)
    {
        await (_setup ??= SetUpAsync());
        await Server.ShellAsync("repor vazio", cancellationToken);
        return Server;
    }

    /// <summary>Faz um pedido e confere a saída e a única frase que volta.</summary>
    internal async Task ShouldAnswerAsync(string request, int exitCode, string sentence, CancellationToken cancellationToken) =>
        await ShouldBeAsync(await Server.AskAsync(request, cancellationToken), request, exitCode, sentence, cancellationToken);

    internal async Task ShouldBeAsync(ScriptResult result, string request, int exitCode, string sentence, CancellationToken cancellationToken)
    {
        // O detalhe fica no servidor: sem ele, a falha do teste não diria nada
        var log = result.ExitCode == exitCode && result.Screen.Contains(sentence, StringComparison.Ordinal) ? "" : await LogAsync(cancellationToken);
        result.Output.TrimEnd('\n').Should().Be(sentence, "é a resposta de '{0}'. No servidor:\n{1}", request, log);
        result.Error.Should().BeEmpty("nada além da frase chega a quem pediu '{0}'", request);
        result.ExitCode.Should().Be(exitCode, "é a saída de '{0}'. No servidor:\n{1}", request, log);
    }

    /// <summary>A versão responde pela entrada, com a imagem, os arquivos e o site dela, e não os de outra.</summary>
    internal async Task ShouldBeOnAirAsync(string version, CancellationToken cancellationToken)
    {
        var page = await Server.LinesAsync("pagina", cancellationToken);
        page.Should().Equal([$"sou a {version}", version], "a {0} responde, com o site.caddy dela na entrada", version);
        await ShouldHaveFilesOfAsync(version, cancellationToken);
    }

    internal async Task ShouldHaveFilesOfAsync(string version, CancellationToken cancellationToken)
    {
        (await Server.ShellAsync($"diferencas {version}", cancellationToken)).Should().BeEmpty("os arquivos do app são os da {0}", version);
        var images = await Server.LinesAsync(
            $$$"""
            git -C "$github" cat-file tag {{{version}}} | sed -n 's/^imagem: //p'
            sed -n 's/^JUKER_IMAGE=//p' "$pasta/.env"
            docker inspect --format '{{.Config.Image}}' juker-juker-1
            """,
            cancellationToken);
        images.Should().HaveCount(3).And.OnlyContain(image => image == images[0], "a imagem da etiqueta, a do .env e a que está rodando são a mesma");
    }

    /// <summary>
    /// O que uma publicação não toca: o <c>.env</c>, menos a linha da imagem, quem assina, a linha da chave do GitHub, a do <c>sudo</c>
    /// e os dois programas.
    /// </summary>
    internal Task<string[]> UntouchedAsync(CancellationToken cancellationToken) => Server.LinesAsync(
        """
        grep -v '^JUKER_IMAGE=' "$pasta/.env"; stat -c '%a %U' "$pasta/.env"
        sha256sum /etc/apps/juker/* /home/publicador/.ssh/authorized_keys /etc/sudoers.d/* /usr/local/bin/porteiro /usr/local/sbin/publicar-app
        """,
        cancellationToken);

    /// <summary>As imagens que as etiquetas destas versões dizem.</summary>
    internal Task<string[]> ImagesOfAsync(CancellationToken cancellationToken, params string[] versions) => Server.LinesAsync(
        $"for v in {string.Join(' ', versions)}; do git -C \"$github\" cat-file tag \"$v\" | sed -n 's/^imagem: //p'; done", cancellationToken);

    internal Task<string> SqlAsync(string sql, CancellationToken cancellationToken) => Server.ShellAsync(
        $"docker exec juker-postgres-1 psql -X -q -A -t -v ON_ERROR_STOP=1 -U juker -d juker -c \"{sql}\"", cancellationToken);

    /// <summary>O fim do registro da última publicação.</summary>
    internal async Task<string> LogAsync(CancellationToken cancellationToken) => (await Server.RunAsync(
        "find /var/log/publicar-app -type f -printf '%T@ %p\\n' | sort -n | tail -n 1 | cut -d ' ' -f 2- | xargs -r tail -n 40", cancellationToken)).Screen;

    private async Task SetUpAsync()
    {
        foreach (var program in (string[])["porteiro.sh", "publicar-app.sh"])
        {
            File.Exists(RepositoryPaths.Combine("deploy", "servidor", program)).Should().BeTrue("quem publica no servidor é o deploy/servidor/{0}", program);
        }

        _server = await PublishServer.StartAsync(CancellationToken.None);

        // Dado um servidor preparado pela pessoa
        var signer = await Server.ShellAsync("cut -d ' ' -f 1,2 /chaves/assina.pub", CancellationToken.None);
        var gitHub = await Server.ShellAsync("cat /chaves/github.pub", CancellationToken.None);
        var prepared = await Server.RunAsync(
            "/codigo/deploy/servidor/preparar-servidor.sh", CancellationToken.None, PublisherAnswers.With($"{signer} publicar", gitHub));
        prepared.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", prepared.Screen);
        var env = await Server.RunAsync("/srv/apps/juker/preparar.sh servidor", CancellationToken.None, $"juker.internal\n{PackageFolder.Contact}\n");
        env.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", env.Screen);
        DatabasePassword = await Server.ShellAsync("sed -n 's/^JUKER_DB_PASSWORD=//p' /srv/apps/juker/.env", CancellationToken.None);

        // E o endereço do repositório e o da imagem passam a ser os deste contêiner, e não os do GitHub
        await Server.ShellAsync(
            $$"""
            sed -i 's|^JUKER_ALERTS_URL=.*|JUKER_ALERTS_URL=https://avisos.exemplo/{{Secret}}|' "$pasta/.env"
            sed -i 's|=https://github.com/|=file:///github/|; s|=ghcr.io/|=127.0.0.1:5000/|' /etc/apps/juker/app.conf
            grep -qx 'repositorio=file:///github/bar/juker.git' /etc/apps/juker/app.conf
            grep -qx 'imagem=127.0.0.1:5000/bar/juker' /etc/apps/juker/app.conf
            printf 'exemplo.internal {\n\trespond "pagina do exemplo"\n}\n' > /srv/apps/entrada/sites/exemplo.caddy
            (cd /srv/apps/entrada && docker compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile < /dev/null)
            ate 'o outro site abrir pela entrada' exemplo_abriu
            montar_base
            comecar_repositorio
            marcar_processos
            guardar vazio
            versao {{First}}
            """,
            CancellationToken.None);

        // Quando a primeira versão é publicada, então ela está no ar
        await ShouldAnswerAsync("situacao", 0, "Nada no ar ainda.", CancellationToken.None);
        await ShouldAnswerAsync($"publicar {First}", 0, $"Versão {First} no ar.", CancellationToken.None);
        await ShouldBeOnAirAsync(First, CancellationToken.None);
        await ShouldAnswerAsync("situacao", 0, $"No ar: {First}. Não há anterior.", CancellationToken.None);
        await Server.ShellAsync($"guardar {First}", CancellationToken.None);

        // E o banco tem as tabelas que o Juker de verdade criaria ao subir: a cópia da madrugada as confere
        var tables = await Server.RunAsync(
            "docker exec -i juker-postgres-1 psql -X -q -v ON_ERROR_STOP=1 -U juker -d juker -f - > /dev/null", CancellationToken.None, JukerSchema.Script);
        tables.ExitCode.Should().Be(0, "as migrations precisam entrar no banco. Tela:\n{0}", tables.Screen);
    }
}
