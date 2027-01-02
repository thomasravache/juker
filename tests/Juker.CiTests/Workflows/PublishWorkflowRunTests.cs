using System.Diagnostics;
using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Workflows;

/// <summary>
/// SPEC-0060:UT-07 — o job do <c>publicar.yml</c> rodado aqui, com um <c>ssh</c> falso: o registro, que é público, só recebe frases da tabela
/// (o lado do GitHub do AB-06). O endereço é de documentação, e as chaves nascem a cada vez.
/// </summary>
[Trait("Category", "Unit")]
[UnsupportedOSPlatform("windows")]
public sealed class PublishWorkflowRunTests : IAsyncLifetime
{
    private const string Host = "203.0.113.7";
    private const string Port = "2222";
    private const string Account = "publicador";
    private const string Unknown = "Não sei o que aconteceu no servidor. Peça a situação.";

    /// <summary>Todas as frases que o servidor pode dizer.</summary>
    public static readonly TheoryData<string> Sentences =
    [
        "Versão v1.2.0 no ar.",
        "Versão v10.20.30 no ar.",
        "A versão v1.2.0 já está no ar.",
        "A versão v1.2.0 não ficou pronta. Continua no ar a v1.1.0.",
        "Nenhuma versão ficou pronta. Entre no servidor.",
        "Pedido recusado.",
        "Falta preparar o servidor. Nada mudou.",
        "Não consegui falar com o GitHub. Nada mudou.",
        "Essa versão não existe.",
        "Essa versão não tem a assinatura de quem publica.",
        "Essa versão não está na main.",
        "Essa versão não é mais nova que a última. Publique de novo, com outro número, ou use voltar.",
        "Não consegui baixar a imagem dessa versão. Nada mudou.",
        "Os arquivos dessa versão têm um erro. Nada mudou.",
        "A cópia do banco falhou. Nada mudou.",
        "Menos de 5 GB livres. Nada mudou.",
        "Já há uma publicação ou uma cópia em andamento.",
        "Não há versão anterior.",
        "No ar: v1.2.0. Anterior: v1.1.0.",
        "No ar: v1.1.0. Não há anterior.",
        "Nada no ar ainda.",
        "A última troca foi cortada no meio. Publique de novo, ou use voltar.",
    ];

    /// <summary>Respostas que não são uma frase da tabela: como bash, o que o <c>ssh</c> falso faz.</summary>
    private static readonly Dictionary<string, string> Strange = new(StringComparer.Ordinal)
    {
        ["nada"] = "exit 0",
        ["texto estranho"] = $"echo 'olá de {Host}'; exit 0",
        ["frase com algo a mais"] = $"echo 'Versão v1.2.0 no ar. {Host}'; exit 0",
        ["frase com algo antes"] = $"echo '{Host}: Pedido recusado.'; exit 1",
        ["endereço no lugar da versão"] = $"echo 'Versão {Host} no ar.'; exit 0",
        ["endereço no lugar da anterior"] = $"echo 'No ar: v1.2.0. Anterior: {Host}.'; exit 0",
        ["versão que não é versão"] = "echo 'Versão v01.2 no ar.'; exit 0",
        ["frase partida em duas linhas"] = $"printf 'Versão v1.2.0\\n{Host} no ar.\\n'; exit 0",
        ["quase a frase"] = "echo 'Pedido recusado!'; exit 1",
        ["comando para o Actions"] = $"echo '::error::{Host}'; echo '::stop-commands::x'; exit 1",
        ["conexão recusada, com o endereço no erro"] = $"echo 'ssh: connect to host {Host} port {Port}: Connection refused' >&2; exit 255",
        ["conexão que cai no meio, com o endereço no erro"] = $"echo 'client_loop: send disconnect'; echo 'Connection to {Host} closed by remote host.' >&2; exit 255",
    };

    private readonly string _folder = Directory.CreateTempSubdirectory("juker-workflow-").FullName;
    private readonly List<Process> _sites = [];
    private string _key = "";
    private string _publicKey = "";
    private string _knownHosts = "";

    public static TheoryData<string> StrangeCases => [.. Strange.Keys];

    public async ValueTask InitializeAsync()
    {
        _key = await NewKeyAsync("entrar");
        _publicKey = await File.ReadAllTextAsync(Path.Combine(_folder, "entrar.pub"), TestContext.Current.CancellationToken);
        await NewKeyAsync("servidor");
        var server = (await File.ReadAllTextAsync(Path.Combine(_folder, "servidor.pub"), TestContext.Current.CancellationToken)).Split(' ');
        _knownHosts = $"[{Host}]:{Port} {server[0]} {server[1]}";
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var site in _sites)
        {
            site.StandardInput.Close();
            await site.WaitForExitAsync(CancellationToken.None);
            site.Dispose();
        }

        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [MemberData(nameof(Sentences))]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task Frase_da_tabela_passa_sozinha(string sentence)
    {
        var log = await RunAsync("publicar", "v1.2.0", $"echo '{sentence}'; exit 0", await SiteAsync());

        log.Should().Equal($"resposta: {sentence}");
    }

    [Theory]
    [MemberData(nameof(StrangeCases))]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task O_que_nao_esta_na_tabela_vira_nao_sei_e_nao_aparece(string name)
    {
        var log = await RunAsync("publicar", "v1.2.0", Strange[name], await SiteAsync());

        log.Should().Equal($"resposta: {Unknown}");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task Aviso_de_outro_programa_do_servidor_nao_aparece_nem_esconde_a_frase()
    {
        // Dado um servidor em que o sudo reclama do próprio nome, nos erros, a cada pedido
        var log = await RunAsync(
            "publicar", "v1.2.0", $"echo 'sudo: unable to resolve host {Host}' >&2; echo 'Versão v1.2.0 no ar.'; exit 0", await SiteAsync());

        log.Should().Equal("resposta: Versão v1.2.0 no ar.");
    }

    [Theory]
    [InlineData("publicar", "v1.2.0", "publicar v1.2.0")]
    [InlineData("voltar", "", "voltar")]
    [InlineData("voltar", "v1.2.0", "voltar")]
    [InlineData("situacao", "", "situacao")]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task Faz_um_pedido_so_ao_servidor_certo_com_a_chave_fechada_que_depois_some(string action, string version, string command)
    {
        await RunAsync(action, version, "echo 'Versão v1.2.0 no ar.'", await SiteAsync());

        // Então uma conexão só, com o pedido exato que o porteiro aceita
        Fake("ssh-vezes").Should().Be("chamado");
        Fake("ssh-comando").Should().Be(command);

        // E ela vai para o servidor do segredo, conferindo quem ele é, sem perguntar nada e só com esta chave
        var options = Fake("ssh-opcoes").Split('\n');
        options.Should().Contain([$"user {Account}", $"hostname {Host}", $"port {Port}", "batchmode yes", "identitiesonly yes"]);
        options.Should().Contain(option => option == "stricthostkeychecking true" || option == "stricthostkeychecking yes");

        // E a chave só era lida por quem a usa, e não ficou na máquina
        Fake("ssh-chave-modo").Should().Be("600");
        Fake("ssh-chave-publica").Split(' ')[1].Should().Be(_publicKey.Split(' ')[1]);
        FilesWith("PRIVATE KEY").Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("203.0.113.99 ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task Servidor_que_nao_se_conhece_nao_recebe_pedido(string knownHosts)
    {
        // Dado um servidor que responderia, e um segredo sem a identidade dele
        _knownHosts = knownHosts;

        var log = await RunAsync("publicar", "v1.2.0", "echo 'Versão v1.2.0 no ar.'", await SiteAsync());

        log.Should().Equal($"resposta: {Unknown}");
        FilesWith("PRIVATE KEY").Should().BeEmpty("a chave some também quando a conexão falha");
    }

    [Theory]
    [InlineData("v1.0.0; touch {0}")]
    [InlineData("$(touch {0})")]
    [InlineData("`touch {0}`")]
    [InlineData("v1.0.0\ntouch {0}")]
    [InlineData("'; touch {0}; '")]
    [InlineData("\"; touch {0}; \"")]
    [InlineData("-oProxyCommand=touch {0}")]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task Versao_estranha_nao_vira_comando_na_maquina_do_GitHub(string version)
    {
        var trace = Path.Combine(_folder, "executou");

        var log = await RunAsync(
            "publicar", string.Format(System.Globalization.CultureInfo.InvariantCulture, version, trace), "echo 'Pedido recusado.'; exit 1", await SiteAsync());

        // Então nada roda aqui, e a resposta continua sendo uma frase
        File.Exists(trace).Should().BeFalse();
        log.Should().ContainSingle().Which.Should().StartWith("resposta: ");
        Fake("ssh-comando").Should().Match(command => command.Length == 0 || command.StartsWith("publicar ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/=500", "/privacidade=200", "/health/ready=404")]
    [InlineData("/=200", "/privacidade=404", "/health/ready=404")]
    [InlineData("/=200", "/privacidade=200", "/health/ready=200")]
    [InlineData("/=200", "/privacidade=200", "/health/ready=503")]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task No_ar_mas_errado_de_fora_diz_a_frase_propria(params string[] pages)
    {
        var log = await RunAsync("voltar", "", "echo 'Versão v1.1.0 no ar.'", await SiteAsync(pages));

        // A última vale: é a que o publicar lê
        log.Should().Equal("resposta: Versão v1.1.0 no ar.", "resposta: Versão v1.1.0 no ar, mas o site não respondeu de fora.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task Site_que_nao_atende_diz_a_frase_propria_sem_mostrar_o_erro()
    {
        // A porta 1 desta máquina não atende ninguém
        var log = await RunAsync("publicar", "v1.2.0", "echo 'Versão v1.2.0 no ar.'", "http://127.0.0.1:1");

        log.Should().Equal("resposta: Versão v1.2.0 no ar.", "resposta: Versão v1.2.0 no ar, mas o site não respondeu de fora.");
    }

    [Theory]
    [InlineData("A versão v1.2.0 não ficou pronta. Continua no ar a v1.1.0.")]
    [InlineData("Nenhuma versão ficou pronta. Entre no servidor.")]
    [InlineData("Essa versão não existe.")]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public async Task Quando_a_versao_nao_entrou_a_conferencia_de_fora_nao_diz_que_ela_esta_no_ar(string sentence)
    {
        var log = await RunAsync("publicar", "v1.2.0", $"echo '{sentence}'; exit 3", "http://127.0.0.1:1");

        log.Should().Equal($"resposta: {sentence}");
    }

    // Roda o job inteiro e devolve o registro, já conferido: nada do servidor nem dos segredos, nem no resumo.
    private async Task<IReadOnlyList<string>> RunAsync(string action, string version, string answer, string site)
    {
        Workflow.Exists(Workflow.PublishFile).Should().BeTrue("o publicar.yml existe (SPEC-0060, seção 6)");
        var workflow = Workflow.Load(Workflow.PublishFile);
        var runner = new JobRunner(workflow, _folder)
            .With("inputs.acao", action).With("inputs.versao", version)
            .With("secrets.PUBLICAR_CHAVE", _key).With("secrets.PUBLICAR_SERVIDOR", $"{Account}@{Host}:{Port}")
            .With("secrets.PUBLICAR_KNOWN_HOSTS", _knownHosts).With("vars.PUBLICAR_SITE", site);
        File.Copy(RepositoryPaths.Combine("tests", "Juker.CiTests", "Workflows", "FakeRunner", "ssh"), Path.Combine(runner.Programs, "ssh"));

        // Esperar entre uma tentativa e outra não muda o que se confere aqui
        File.CreateSymbolicLink(Path.Combine(runner.Programs, "sleep"), "/usr/bin/true");
        await File.WriteAllTextAsync(Path.Combine(runner.Programs, "ssh-resposta"), $"{answer}\n", TestContext.Current.CancellationToken);

        var steps = await runner.RunAsync(workflow.Jobs.Should().ContainSingle("o workflow faz uma coisa só").Which.Key);

        steps.Should().Contain(step => step.Ran);
        var published = string.Concat(steps.Select(step => step.Log)) + runner.Summary();
        published.Should().NotContainAny(Host, Port, Account, "PRIVATE KEY", _key.Split('\n')[1]);
        return [.. string.Concat(steps.Select(step => step.Log)).Split('\n', StringSplitOptions.RemoveEmptyEntries)];
    }

    private string Fake(string name)
    {
        var path = Path.Combine(_folder, "programas", name);
        return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
    }

    private async Task<string> NewKeyAsync(string name)
    {
        var path = Path.Combine(_folder, name);
        var result = await ProcessRunner.RunAsync(
            "/usr/bin/ssh-keygen", ["-q", "-t", "ed25519", "-N", "", "-C", "teste", "-f", path], TestContext.Current.CancellationToken);
        result.ExitCode.Should().Be(0, result.Output);
        var key = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        File.Delete(path);
        return key;
    }

    private async Task<string> SiteAsync(params string[] pages)
    {
        var start = new ProcessStartInfo("/usr/bin/python3") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false };
        string[] right = ["/=200", "/privacidade=200", "/health/ready=404"];
        foreach (var argument in new[] { "-I", RepositoryPaths.Combine("tests", "Juker.CiTests", "Workflows", "FakeRunner", "site.py") }.Concat(pages is [] ? right : pages))
        {
            start.ArgumentList.Add(argument);
        }

        var site = Process.Start(start)!;
        _sites.Add(site);
        return $"http://127.0.0.1:{await site.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken)}";
    }

    // O que sobrou na máquina do GitHub: a pasta pessoal, a de trabalho e a temporária.
    private List<string> FilesWith(string text) =>
        [.. Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Where(file => File.ReadAllText(file).Contains(text, StringComparison.Ordinal))];
}
