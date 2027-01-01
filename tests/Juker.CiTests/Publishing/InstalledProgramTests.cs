using System.Runtime.Versioning;
using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>
/// SPEC-0060:UT-05 — quem pede a senha é o programa instalado, com os programas das pastas do root: nada do que a pessoa ou o repositório
/// configuram muda o que é assinado, nem com que conta (AB-07).
/// </summary>
[Trait("Category", "Unit")]
[UnsupportedOSPlatform("windows")]
public sealed class InstalledProgramTests
{
    private const string UpdateCommand = "publicar atualizar";

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Programas_funcoes_variaveis_e_configuracoes_da_pessoa_nao_sao_usados()
    {
        // Dada uma main com outro publicar.sh e atributos do git que pedem um filtro
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        var commit = await computer.ReleaseAsync(
            "fix: conta certa", (PublishingComputer.ProgramInRepository, "#!/bin/bash\necho estranho >> ~/usado\n"), (".gitattributes", "* filter=estranho ident\n"));
        github.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        // E uma pessoa dentro da pasta do código, com tudo o que dá para mexer já mexido
        var hostile = await HostileEnvironment.PrepareAsync(computer);
        var before = Snapshot(computer);
        var installed = await File.ReadAllTextAsync(computer.Program, TestContext.Current.CancellationToken);

        // Quando ela publica
        var session = await computer.RunAsync(["juker"], Questions.Usual(computer.Password), hostile.Variables, hostile.CodeFolder);

        // Então nada disso foi usado, nem chegou aos programas que o publicar chama
        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        hostile.Used().Should().BeEmpty();
        github.Lines("ambiente-estranho.log").Should().BeEmpty("o git, o curl e o ssh-keygen recebem um ambiente limpo");
        github.Records("chamadas.jsonl").SelectMany(call => call.GetProperty("estranhas").EnumerateArray().Select(name => name.GetString()))
            .Should().BeEmpty("o gh recebe um ambiente limpo");
        github.Records("pedidos.jsonl").Where(request => request.GetProperty("estranho").GetBoolean()).Should().BeEmpty();
        github.Records("pedidos.jsonl").Select(request => request.GetProperty("conta").GetString())
            .Should().Contain(FakeGitHubServer.Account).And.NotContain(FakeGitHubServer.OtherAccount, "a senha do ~/.netrc é de outra conta");
        File.Exists(Path.Combine(hostile.Folder, "rastro")).Should().BeFalse("o rastro do git mostraria a senha da conta");

        // E a etiqueta sai com a chave certa, no commit certo
        (await computer.ReadTagAsync("v1.0.1")).Commit.Should().Be(commit);
        (await computer.IsSignedAsync("v1.0.1")).Should().BeTrue();

        // E o programa instalado e os arquivos da pessoa continuam como estavam
        (await File.ReadAllTextAsync(computer.Program, TestContext.Current.CancellationToken)).Should().Be(installed);
        Snapshot(computer).Should().BeEquivalentTo(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Usa_a_conta_do_app_sem_trocar_a_ativa_e_sem_mostrar_a_senha_dela_em_lugar_nenhum()
    {
        // Dada outra conta ativa no gh
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        await computer.ReleaseAsync("fix: conta certa");
        github.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));
        var token = github.TokenOf(FakeGitHubServer.Account);

        var session = await computer.PublishAsync();

        // Então a etiqueta e todo pedido saem pela conta do app, e a ativa continua a mesma
        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        var calls = github.Records("chamadas.jsonl")
            .Select(call => (Account: call.GetProperty("conta").GetString(), Text: string.Join(' ', call.GetProperty("argumentos").EnumerateArray())))
            .ToList();
        calls.Where(call => !call.Text.StartsWith("auth ", StringComparison.Ordinal) && !call.Text.StartsWith("--version", StringComparison.Ordinal))
            .Should().NotBeEmpty().And.OnlyContain(call => call.Account == FakeGitHubServer.Account);
        calls.Should().NotContain(call => call.Text.StartsWith("auth switch", StringComparison.Ordinal) || call.Text.StartsWith("auth log", StringComparison.Ordinal));
        ((string?)github.State()["ativa"]).Should().Be(FakeGitHubServer.OtherAccount);
        var push = github.Records("envios.jsonl").Should().ContainSingle().Which;
        push.GetProperty("conta").GetString().Should().Be(FakeGitHubServer.Account);

        // E a senha dela não aparece na tela, num argumento nem num arquivo, nem durante o envio
        session.Screen.Should().NotContain(token).And.NotContain(computer.Password);
        github.Lines("programas.log").Should().NotBeEmpty().And.NotContain(line => line.Contains(token, StringComparison.Ordinal));
        calls.Should().NotContain(call => call.Text.Contains(token, StringComparison.Ordinal));
        push.GetProperty("arquivos_com_a_senha").EnumerateArray().Should().BeEmpty();
        FilesWith(computer, token).Should().BeEmpty();

        // E nada fica na pasta de arquivos temporários
        Directory.EnumerateFileSystemEntries(Path.Combine(github.Folder, "temporarios")).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Repositorio_e_conta_sao_perguntados_so_na_primeira_vez()
    {
        await using var computer = await PublishingComputer.StartAsync();
        computer.GitHub.MakeReady(computer.FirstCommit);

        var first = await computer.PublishAsync();
        var second = await computer.PublishAsync();

        first.Asked(Questions.Repository).Should().BeTrue("tela:\n{0}", first.Screen);
        first.Asked(Questions.Account).Should().BeTrue();
        second.Asked(Questions.Repository).Should().BeFalse();
        second.Asked(Questions.Account).Should().BeFalse();
        second.Asked(Questions.Again).Should().BeTrue("a segunda chega ao mesmo lugar. Tela:\n{0}", second.Screen);
        File.Exists(Path.Combine(computer.Home, ".config", "publicar", "juker.conf")).Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Conta_que_o_gh_nao_conhece_e_dita_pelo_nome()
    {
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");

        var session = await computer.PublishAsync(new Reply(Questions.Account, "ninguem\n"));

        session.ExitCode.Should().Be(1, "tela:\n{0}", session.Screen);
        session.LastLines().Should().Contain("ninguem");
        await computer.ShouldHaveSentNothingAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Gh_que_so_existe_na_pasta_da_pessoa_nao_e_usado()
    {
        // Dado um computador sem o gh do repositório oficial, e com um na pasta da pessoa
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        var hostile = await HostileEnvironment.PrepareAsync(computer);
        File.Delete(Path.Combine(computer.GitHub.Folder, "programas", "gh"));

        var session = await computer.RunAsync(["juker"], Questions.Usual(computer.Password), hostile.Variables);

        session.ExitCode.Should().Be(1, "tela:\n{0}", session.Screen);
        session.LastLines().Should().MatchRegex(@"\bgh\b");
        hostile.Used().Should().BeEmpty();
        await computer.ShouldHaveSentNothingAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Programa_antigo_avisa_continua_com_o_instalado_e_atualizar_poe_o_da_ultima_assinada()
    {
        // Dadas uma versão assinada com um programa mais novo, uma etiqueta alta sem assinatura com outro e uma main com mais outro
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        var installed = await File.ReadAllTextAsync(computer.Program, TestContext.Current.CancellationToken);
        var newer = $"{installed}# o da última assinada, com uma linha a mais: $Id$\n";
        var signed = await computer.ReleaseAsync("fix: programa novo", (PublishingComputer.ProgramInRepository, newer), (".gitattributes", "*.sh ident\n"));
        await github.TagAsync(computer.OpenKey, "v1.0.1", signed);
        var unsigned = await github.CommitAsync("fix: outro", (PublishingComputer.ProgramInRepository, "#!/bin/bash\necho sem assinatura\n"));
        await github.TagAsync(key: null, "v8.0.0", unsigned);
        await github.CommitAsync("fix: mais outro", (PublishingComputer.ProgramInRepository, "#!/bin/bash\necho da main\n"));
        await github.PushAsync();
        github.MakeReady(await github.HeadAsync());

        // Quando a pessoa publica, então ele avisa e continua, com o programa de antes
        var warned = await computer.PublishAsync(new Reply(Questions.Password, "\u0003"));
        warned.BeforePassword().Should().Contain(UpdateCommand);
        (await File.ReadAllTextAsync(computer.Program, TestContext.Current.CancellationToken)).Should().Be(installed);
        github.Lines("sudo.log").Should().BeEmpty("só o atualizar troca o programa");

        // Quando ela atualiza, então entra o da última versão assinada, byte por byte, pelo sudo
        var updated = await computer.RunAsync(["atualizar"], Questions.Usual(computer.Password));
        updated.ExitCode.Should().Be(0, "tela:\n{0}", updated.Screen);
        (await File.ReadAllTextAsync(computer.Program, TestContext.Current.CancellationToken)).Should().Be(newer);
        ((int)File.GetUnixFileMode(computer.Program)).Should().Be(Convert.ToInt32("755", 8));
        github.Lines("sudo.log").Should().NotBeEmpty();

        // E o aviso some
        var after = await computer.PublishAsync(new Reply(Questions.Password, "\u0003"));
        after.BeforePassword().Should().NotContain(UpdateCommand);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Atualizar_sem_nenhuma_versao_assinada_nao_troca_nada()
    {
        await using var computer = await PublishingComputer.StartWithoutKeyAsync();
        await computer.InstallKeyAsync();
        await computer.GitHub.TagAsync(key: null, "v1.0.0", computer.FirstCommit);
        var installed = await File.ReadAllTextAsync(computer.Program, TestContext.Current.CancellationToken);

        var session = await computer.RunAsync(["atualizar"], Questions.Usual(computer.Password));

        session.ExitCode.Should().Be(1, "tela:\n{0}", session.Screen);
        (await File.ReadAllTextAsync(computer.Program, TestContext.Current.CancellationToken)).Should().Be(installed);
        computer.GitHub.Lines("sudo.log").Should().BeEmpty();
    }

    // Os arquivos da pessoa e a configuração da pasta do código, menos o que é do próprio publicar.
    private static Dictionary<string, string> Snapshot(PublishingComputer computer) =>
        new[] { computer.Home, Path.Combine(computer.GitHub.Folder, "codigo") }
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            .Where(file => !file.StartsWith(Path.Combine(computer.Home, ".config", "publicar"), StringComparison.Ordinal))
            .ToDictionary(file => file, file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))), StringComparer.Ordinal);

    private static IEnumerable<string> FilesWith(PublishingComputer computer, string text) =>
        Directory.EnumerateFiles(computer.Home, "*", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains(text, StringComparison.Ordinal));
}
