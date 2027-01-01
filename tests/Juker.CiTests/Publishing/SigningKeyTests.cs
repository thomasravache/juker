using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>SPEC-0060:UT-05 — a chave de quem assina: nasce com senha, fica só com a pessoa, e a segunda via vale o mesmo.</summary>
[Trait("Category", "Unit")]
[UnsupportedOSPlatform("windows")]
public sealed partial class SigningKeyTests
{
    private const string NewPassword = "uma frase comprida";

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Criar_chave_pede_senha_guarda_so_para_a_pessoa_e_mostra_a_linha_publica()
    {
        await using var computer = await PublishingComputer.StartWithoutKeyAsync();

        var session = await computer.RunAsync(["criar-chave"], [Questions.PasswordIs(NewPassword, times: 2)]);

        // Então a tela tem uma linha pública só, e é a da chave
        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        var line = PublicLine().Matches(session.Screen).Should().ContainSingle("o passo 7 do servidor recebe esta linha").Which.Value;
        session.Screen.Should().NotContain(NewPassword).And.NotContain("PRIVATE KEY");

        // E a chave está em ~/.config/publicar, fechada e com senha
        var key = PrivateKey(computer);
        File.GetUnixFileMode(key).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.GetUnixFileMode(Path.GetDirectoryName(key)!).Should()
            .Be(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        (await OpenAsync(key, "")).ExitCode.Should().NotBe(0, "sem senha ela não abre");
        (await OpenAsync(key, NewPassword)).StandardOutput.Should().StartWith(string.Join(' ', line.Split(' ')[..2]));
        Directory.Exists(Path.Combine(computer.Home, ".ssh")).Should().BeFalse("ela não se mistura com as de entrar em servidor");
    }

    [Theory]
    [InlineData("nova")]
    [InlineData("segunda via")]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Chave_sem_senha_nao_fica(string kind)
    {
        await using var computer = await PublishingComputer.StartWithoutKeyAsync();
        string[] arguments = kind is "nova" ? ["criar-chave"] : ["criar-chave", computer.OpenKey];

        // Se ele insistir, a pessoa desiste
        var session = await computer.RunAsync(arguments, [new(Questions.Password, "\n", Times: 2), new(Questions.Password, "\u0003")]);

        session.ExitCode.Should().NotBe(0);
        PrivateKeys(computer).Should().BeEmpty("quem achasse o arquivo assinaria");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Criar_chave_de_novo_nao_apaga_a_que_existe()
    {
        await using var computer = await PublishingComputer.StartWithoutKeyAsync();
        await computer.InstallKeyAsync();
        var before = await File.ReadAllTextAsync(PrivateKey(computer), TestContext.Current.CancellationToken);

        await computer.RunAsync(["criar-chave"], [Questions.PasswordIs(NewPassword, times: 2), new(".", "\u0003")]);

        (await File.ReadAllTextAsync(PrivateKey(computer), TestContext.Current.CancellationToken)).Should().Be(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Num_computador_novo_a_segunda_via_mostra_a_mesma_lista_e_assina_igual()
    {
        // Dados o computador de sempre, em que a pessoa leu a lista e parou, e uma etiqueta que não vale
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.ReleaseAsync("feat: cardápio", ("deploy/novo.sh", "id"));
        await computer.GitHub.TagAsync(key: null, "v5.0.0", commit);
        var before = await computer.PublishAsync(new Reply(Questions.Password, "\u0003"));

        // Quando a pasta pessoal é outra, com a segunda via
        Directory.Delete(computer.Home, recursive: true);
        Directory.CreateDirectory(computer.Home);
        var installed = await computer.InstallKeyAsync();
        PublicLine().Matches(installed.Screen).Should().ContainSingle().Which.Value
            .Should().StartWith(string.Join(' ', (await File.ReadAllTextAsync($"{computer.OpenKey}.pub", TestContext.Current.CancellationToken)).Split(' ')[..2]));
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v5.1.0 no ar."));
        var after = await computer.PublishAsync();

        // Então a lista é a mesma, e a assinatura vale
        after.ExitCode.Should().Be(0, "tela:\n{0}", after.Screen);
        after.BeforePassword().Should().Be(before.BeforePassword()).And.Contain("feat: cardápio").And.Contain("v5.0.0");
        (await computer.IsSignedAsync("v5.1.0")).Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-05")]
    public async Task Chave_aberta_no_agente_de_chaves_nao_dispensa_a_senha()
    {
        // Dado um agente de chaves com a mesma chave já aberta
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        var socket = Path.Combine(computer.GitHub.Folder, "agente");
        using var agent = System.Diagnostics.Process.Start("/usr/bin/ssh-agent", ["-D", "-a", socket]);
        try
        {
            SpinWait.SpinUntil(() => File.Exists(socket), TimeSpan.FromSeconds(10)).Should().BeTrue("o agente do teste abre");
            var environment = computer.Environment;
            environment["SSH_AUTH_SOCK"] = socket;
            var added = await ProcessRunner.RunAsync("/usr/bin/ssh-add", ["-q", computer.OpenKey], TestContext.Current.CancellationToken, environment: environment);
            added.ExitCode.Should().Be(0, added.Output);

            // Quando a pessoa erra a senha, então nada é assinado
            var session = await computer.RunAsync(
                ["juker"], [Questions.PasswordIs("senha errada", times: 9), .. Questions.Usual(computer.Password)], environment);

            session.Asked(Questions.Password).Should().BeTrue("a senha é digitada a cada vez. Tela:\n{0}", session.Screen);
            session.ExitCode.Should().Be(1);
            await computer.ShouldHaveSentNothingAsync();
        }
        finally
        {
            agent.Kill();
            await agent.WaitForExitAsync(CancellationToken.None);
        }
    }

    private static string PrivateKey(PublishingComputer computer) => PrivateKeys(computer).Should().ContainSingle().Which;

    // O nome do arquivo não está no contrato, só a pasta.
    private static List<string> PrivateKeys(PublishingComputer computer) =>
        [.. Directory.EnumerateFiles(computer.Home, "*", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).StartsWith("-----BEGIN OPENSSH", StringComparison.Ordinal))
            .Select(file =>
            {
                Path.GetRelativePath(computer.Home, file).Should().StartWith(Path.Combine(".config", "publicar"));
                return file;
            })];

    private static Task<ProcessResult> OpenAsync(string key, string password) =>
        ProcessRunner.RunAsync("/usr/bin/ssh-keygen", ["-y", "-P", password, "-f", key], TestContext.Current.CancellationToken);

    [GeneratedRegex(@"^ssh-ed25519 AAAA[A-Za-z0-9+/=]+ publicar$", RegexOptions.Multiline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PublicLine();
}
