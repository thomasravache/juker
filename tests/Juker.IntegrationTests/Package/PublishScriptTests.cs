using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>publicar.sh</c> que recusa ou falha, com um servidor falso. A publicação que dá certo está no <see cref="ServerPackageTests"/>.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class PublishScriptTests : IAsyncLifetime
{
    private const string Script = "publicar.sh";
    private const string Yes = "PUBLICAR\n";
    private const string Usage = "Uso: ./servidor/publicar.sh juker@juker.meubar.com.br [imagem]";
    private const string NotTested = "Rode ./atualizar.sh antes: a imagem que vai para o servidor é a que já funcionou nesta máquina.";
    private const string SecretOfThisMachine = "chave-desta-maquina";

    private const string ServerEnv = "JUKER_DOMAIN=juker.internal\nJUKER_DB_PASSWORD=ficticia\nJUKER_IMAGE=juker:antes\n";

    private readonly BarPackage _machine = new("juker.internal");
    private readonly FakeServer _server = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // Dado o pacote desta máquina, com um segredo no .env, um .env antigo e uma cópia do banco
    public async ValueTask InitializeAsync()
    {
        var folder = _machine.Folder;
        var preparation = await _machine.PrepareAsync(Cancellation);
        preparation.ExitCode.Should().Be(0, "o preparar.sh precisa criar o .env. Tela:\n{0}", preparation.Screen);
        folder.SetVariable("YOUTUBE_API_KEY", SecretOfThisMachine);
        File.Copy(folder.EnvFile, Path.Combine(folder.Deploy, ".env.antigo"));
        Directory.CreateDirectory(folder.Backups);
        await File.WriteAllTextAsync(Path.Combine(folder.Backups, "x.dump"), SecretOfThisMachine, Cancellation);
    }

    public async ValueTask DisposeAsync()
    {
        _server.Dispose();
        await _machine.DisposeAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public Task Sem_destino_mostra_o_uso() =>
        ShouldRefuseAsync([], Yes, Usage);

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public Task Sem_imagem_no_comando_nem_no_env_manda_testar_nesta_maquina_antes() =>
        ShouldRefuseAsync([FakeServer.Destination], Yes, NotTested);

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public Task Imagem_que_nao_existe_nesta_maquina_e_recusada() =>
        ShouldRefuseAsync([FakeServer.Destination, "juker:nao-existe"], Yes, "A imagem juker:nao-existe não está nesta máquina.");

    [Theory]
    [InlineData("-oProxyCommand=x@h")]
    [InlineData("juker@h;id")]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Destino_que_viraria_opcao_do_ssh_ou_comando_e_recusado(string destination) =>
        await ShouldRefuseAsync([destination, await ImageAsync()], Yes, Usage);

    [Theory]
    [InlineData("x;id")]
    [InlineData("--help")]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public Task Imagem_que_viraria_comando_do_servidor_e_recusada(string image)
    {
        _server.PretendEveryImageIsHere();
        return ShouldRefuseAsync([FakeServer.Destination, image], Yes, $"A imagem {image} não está nesta máquina.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Imagem_do_env_que_uma_atualizacao_cortada_deixou_nao_e_publicada()
    {
        // Dado um .env com a imagem que ainda não tinha sido aprovada quando a luz acabou
        _machine.Folder.SetVariable("JUKER_IMAGE", await ImageAsync());
        await File.WriteAllTextAsync(Path.Combine(_machine.Folder.Deploy, ".versao-anterior"), "juker:antes\n", Cancellation);

        await ShouldRefuseAsync([FakeServer.Destination], Yes, NotTested);
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Imagem_do_env_nao_e_publicada_no_meio_de_uma_atualizacao()
    {
        // Dado o atualizar.sh desta máquina parado no meio
        using var machine = new SimulatedPackage();
        await machine.PutOnAirAsync("juker:boa", Cancellation);
        _server.PretendEveryImageIsHere();
        var stop = machine.StopAt("*pg_dump*");

        // Quando alguém publica sem dizer a imagem
        ScriptResult? refused = null;
        var update = await machine.RunAsync("atualizar.sh", ["juker:nova"], Cancellation, async _ =>
        {
            await machine.ArrivedAsync(stop, Cancellation);
            refused = await _server.RunAsync(machine.Folder, Script, [FakeServer.Destination], Cancellation, Yes);
            SimulatedPackage.Release(stop);
        });

        // Então nada sai daqui, e a atualização termina
        refused!.Error.Should().Contain("Outro comando do Juker está rodando nesta pasta. Espere ele terminar e tente de novo.");
        refused.ExitCode.Should().Be(1);
        _server.Destinations.Should().BeEmpty("o ssh nem é chamado");
        update.ExitCode.Should().Be(0, "a atualização continua. Tela:\n{0}", update.Screen);
    }

    [Theory]
    [InlineData("sim\n")]
    [InlineData("publicar\n")]
    [InlineData("")]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Sem_digitar_PUBLICAR_nada_sai_desta_maquina(string answer) =>
        await ShouldRefuseAsync([FakeServer.Destination, await ImageAsync()], answer, "Nada foi publicado.");

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Pergunta_diz_a_imagem_o_destino_e_que_o_bar_precisa_estar_fechado()
    {
        var image = await ImageAsync();

        var result = await _server.RunInTerminalAsync(_machine.Folder, Script, [FakeServer.Destination, image], "sim\n", Cancellation);

        result.Output.Should().Contain(
            $"Isto põe {image} no ar em {FakeServer.Destination}. Faça só com o bar fechado. Digite PUBLICAR para continuar: ");
        result.Output.Should().Contain("Nada foi publicado.");
        result.ExitCode.Should().Be(1);
        _server.Destinations.Should().BeEmpty("sem PUBLICAR, o ssh nem é chamado");
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Conexao_recusada_nao_publica_nada()
    {
        _server.Connection = ConnectionMode.Refused;

        var result = await PublishAsync(await ImageAsync());

        result.Error.Should().Contain($"Não consegui falar com {FakeServer.Destination}. Nada foi publicado.");
        result.ExitCode.Should().Be(1);
        ShouldHaveCalledOnlyTheServer();
        _server.Files().Should().BeEmpty();
        _server.DockerCalls.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Servidor_sem_env_recebe_os_arquivos_do_pacote_e_nenhum_segredo_desta_maquina()
    {
        // Quando a primeira publicação encontra um servidor sem .env
        var result = await PublishAsync(await ImageAsync());

        // Então ela para e diz o que fazer, sem mandar a imagem nem rodar o atualizar.sh de lá
        result.Error.Should().Contain(
            "Os arquivos chegaram, mas falta o .env no servidor. Entre nele, rode sudo /srv/apps/juker/preparar.sh servidor e publique de novo.");
        result.ExitCode.Should().Be(1);
        ShouldHaveCalledOnlyTheServer();
        result.Screen.Should().NotContain("Falta o .env. Rode ./preparar.sh primeiro.", "é o que o atualizar.sh diria");
        _server.DockerCalls.Should().BeEmpty();

        // E chegaram os arquivos da lista, iguais aos daqui. O comum.bash, que os scripts leem, é o único que pode vir a mais
        var folder = _machine.Folder.Deploy;
        var expected = FakeServer.FilesOf(folder).Where(IsPublished).ToList();
        expected.Should().Contain(["servidor/cloud-init.yaml", "servidor/publicar.sh", "servidor/copia-diaria.sh", "servidor/baixar-copia.sh"]);
        expected.Should().Contain(
            ["site.caddy", "geral.caddy", "compose.servidor.yaml", "entrada/compose.yaml", "entrada/Caddyfile", "servidor/preparar-servidor.sh"],
            "o servidor também precisa do que põe o site na entrada");
        var arrived = _server.Files();
        arrived.Should().Contain(expected);
        arrived.Except(expected, StringComparer.Ordinal).Should().BeSubsetOf(["comum.bash"], "a lista é do que vai, e nada mais escapa");
        foreach (var file in arrived)
        {
            var (here, there) = (Path.Combine(folder, file), Path.Combine(_server.Deploy, file));
            (await File.ReadAllBytesAsync(there, Cancellation)).Should().Equal(await File.ReadAllBytesAsync(here, Cancellation), "é o {0}", file);
            File.GetUnixFileMode(there).HasFlag(UnixFileMode.UserExecute)
                .Should().Be(File.GetUnixFileMode(here).HasFlag(UnixFileMode.UserExecute), "é o {0}", file);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Arquivos_cortados_no_caminho_nao_trocam_nenhum_do_servidor()
    {
        // Dado um servidor com .env e os arquivos da versão de antes, e uma conexão que cai no meio dos novos
        await File.WriteAllTextAsync(_server.EnvFile, ServerEnv, Cancellation);
        foreach (var file in FakeServer.FilesOf(_machine.Folder.Deploy).Where(IsPublished))
        {
            var path = Path.Combine(_server.Deploy, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, $"{file} de antes", Cancellation);
        }

        var before = await ServerContentAsync();
        _server.Connection = ConnectionMode.CutFiles;

        var result = await PublishAsync(await ImageAsync());

        // Então nada muda lá: um script pela metade deixaria o servidor sem como copiar nem atualizar
        result.Error.Should().Contain($"Não consegui falar com {FakeServer.Destination}. Nada foi publicado.");
        result.ExitCode.Should().Be(1);
        ShouldHaveCalledOnlyTheServer();
        (await ServerContentAsync()).Should().Equal(before);
        _server.DockerCalls.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-01")]
    public async Task Imagem_cortada_no_caminho_nao_troca_nada_no_servidor()
    {
        // Dado um servidor com .env e uma conexão que cai no meio da imagem
        await File.WriteAllTextAsync(_server.EnvFile, ServerEnv, Cancellation);
        _server.Connection = ConnectionMode.Cut;

        var result = await PublishAsync(await ImageAsync());

        // Então o docker load de lá recebeu metade, e o atualizar.sh, que usa o Compose, não rodou
        result.Error.Should().Contain("A imagem não chegou inteira. Nada foi trocado no servidor.");
        result.ExitCode.Should().Be(1);
        ShouldHaveCalledOnlyTheServer();
        _server.DockerCalls.Should().Contain(call => call.StartsWith("load", StringComparison.Ordinal))
            .And.NotContain(call => call.StartsWith("compose", StringComparison.Ordinal));
        (await File.ReadAllTextAsync(_server.EnvFile, Cancellation)).Should().Be(ServerEnv);
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-02")]
    public async Task Se_o_atualizar_do_servidor_falha_o_publicar_mostra_o_que_ele_disse_e_tambem_falha()
    {
        // Dado um servidor com .env, onde o Compose não funciona
        await File.WriteAllTextAsync(_server.EnvFile, ServerEnv, Cancellation);

        var result = await PublishAsync(await ImageAsync());

        // Então a imagem chega, e a recusa do atualizar.sh aparece aqui
        result.Screen.Should().Contain("A cópia falhou. Nada foi atualizado.");
        result.ExitCode.Should().Be(1);
        _server.DockerCalls.Should().Contain(call => call.StartsWith("compose", StringComparison.Ordinal));
        (await File.ReadAllTextAsync(_server.EnvFile, Cancellation)).Should().Be(ServerEnv);
    }

    private static bool IsPublished(string file) =>
        file is "compose.yaml" or "compose.servidor.yaml" or "Caddyfile" or "site.caddy" or "geral.caddy" or ".env.exemplo"
        || file.StartsWith("servidor/", StringComparison.Ordinal)
        || file.StartsWith("entrada/", StringComparison.Ordinal)
        || (!file.Contains('/', StringComparison.Ordinal) && file.EndsWith(".sh", StringComparison.Ordinal));

    // Uma imagem pequena que está nesta máquina. Ela nunca sobe.
    private async Task<string> ImageAsync() => await _machine.TagAsync(await _machine.CaddyImageAsync(Cancellation), Cancellation);

    private async Task<string[]> ServerContentAsync()
    {
        var entries = new List<string>();
        foreach (var file in _server.Files())
        {
            entries.Add($"{file}: {await File.ReadAllTextAsync(Path.Combine(_server.Deploy, file), Cancellation)}");
        }

        return [.. entries];
    }

    private Task<ScriptResult> PublishAsync(string image) =>
        _server.RunAsync(_machine.Folder, Script, [FakeServer.Destination, image], Cancellation, Yes);

    private async Task ShouldRefuseAsync(string[] arguments, string answer, string message)
    {
        var result = await _server.RunAsync(_machine.Folder, Script, arguments, Cancellation, answer);

        result.Error.Should().Contain(message);
        result.ExitCode.Should().Be(1);
        _server.Destinations.Should().BeEmpty("o ssh nem é chamado");
        _server.Files().Should().BeEmpty();
    }

    private void ShouldHaveCalledOnlyTheServer() => _server.Destinations.Should().NotBeEmpty("quem fala com o servidor é o ssh falso")
        .And.OnlyContain(destination => destination == FakeServer.Destination);
}
