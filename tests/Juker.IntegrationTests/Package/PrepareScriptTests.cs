using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>preparar.sh</c>, que não usa o Docker.</summary>
[Trait("Category", "Unit")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class PrepareScriptTests
{
    private const string BadAddress = "Digite só o nome do site, como juker.meubar.com.br. Número de IP não serve: o YouTube recusa vídeos.";
    private const string BadContact = "Digite um e-mail ou telefone de até 120 letras, sem aspas nem barra invertida.";
    private const string GoodAddress = "juker.meubar.com.br";

    private const UnixFileMode OnlyOwner = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-02")]
    public async Task Cria_o_env_so_do_dono_com_senha_sorteada_que_nao_aparece_na_tela()
    {
        // Dado duas cópias do pacote
        using var first = new PackageFolder();
        using var second = new PackageFolder();

        // Quando as duas são preparadas, com espaços sobrando e maiúsculas no endereço
        var firstPassword = await PrepareAndReadPasswordAsync(first);
        var secondPassword = await PrepareAndReadPasswordAsync(second);

        // Então cada uma tem a sua senha
        firstPassword.Should().NotBe(secondPassword);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-02")]
    public async Task Aceita_localhost_e_contato_de_120_letras()
    {
        using var folder = new PackageFolder();
        var contact = new string('ã', 120);

        var result = await folder.PrepareAsync("localhost", contact, TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        EnvLines(folder).Should().Contain(["JUKER_DOMAIN=localhost", $"JUKER_CONTACT='{contact}'"]);
    }

    [Theory]
    [InlineData("https://juker.meubar.com.br")]
    [InlineData("juker.meubar.com.br:8443")]
    [InlineData("juker.meubar.com.br/tv")]
    [InlineData("192.168.0.10")]
    [InlineData("juker")]
    [InlineData("josé.bar.com")]
    [InlineData("juker.josé.com.br")]
    [InlineData("juker.bar.josé")]
    [InlineData("")]
    [Trait("Spec", "SPEC-0035:UT-03")]
    public Task Recusa_o_endereco_que_nao_e_nome_de_site(string address) =>
        ShouldRefuseAsync(address, PackageFolder.Contact, BadAddress);

    [Theory]
    [InlineData("")]
    [InlineData("D'Avila")]
    [InlineData(@"a\b")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901")]
    [Trait("Spec", "SPEC-0035:UT-03")]
    public Task Recusa_o_contato_vazio_longo_ou_com_aspas_e_barra(string contact) =>
        ShouldRefuseAsync(GoodAddress, contact, BadContact);

    [Fact]
    [Trait("Spec", "SPEC-0035:UT-03")]
    public async Task Nao_mexe_no_env_que_ja_existe()
    {
        // Dado uma pasta que já tem .env
        using var folder = new PackageFolder();
        byte[] existing = [.. "JUKER_DOMAIN=outro.bar.com.br\nJUKER_DB_PASSWORD=ficticia\n"u8];
        await File.WriteAllBytesAsync(folder.EnvFile, existing, TestContext.Current.CancellationToken);

        // Quando o preparar.sh roda com respostas boas
        var result = await folder.PrepareAsync(GoodAddress, PackageFolder.Contact, TestContext.Current.CancellationToken);

        // Então ele recusa e o arquivo fica igual, byte por byte
        result.Error.Should().Contain("Já existe um .env nesta pasta. Nada foi mudado.");
        result.ExitCode.Should().Be(1);
        (await File.ReadAllBytesAsync(folder.EnvFile, TestContext.Current.CancellationToken)).Should().Equal(existing);
    }

    private static async Task<string> PrepareAndReadPasswordAsync(PackageFolder folder)
    {
        var result = await folder.PrepareAsync(" Juker.MeuBar.com.br ", $" {PackageFolder.Contact} ", TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        result.Output.Should().Contain("Pronto: .env criado. Agora rode ./atualizar.sh");
        File.GetUnixFileMode(folder.EnvFile).Should().Be(OnlyOwner);
        EnvLines(folder).Should().Contain(["JUKER_DOMAIN=juker.meubar.com.br", "JUKER_CONTACT='bar@exemplo.com / #2 & $HOME'"]);
        folder.Variable("JUKER_IMAGE").Should().BeNullOrEmpty("quem escreve a imagem é o atualizar.sh");

        var password = folder.Variable("JUKER_DB_PASSWORD");
        password.Should().NotBeNull().And.MatchRegex(Password());
        result.Screen.Contains(password!, StringComparison.Ordinal).Should().BeFalse("a senha não aparece na tela");
        return password;
    }

    private static async Task ShouldRefuseAsync(string address, string contact, string message)
    {
        using var folder = new PackageFolder();
        var before = Files(folder);

        var result = await folder.PrepareAsync(address, contact, TestContext.Current.CancellationToken);

        result.Error.Should().Contain(message);
        result.ExitCode.Should().Be(1);
        Files(folder).Should().BeEquivalentTo(before, "a recusa não deixa arquivo nenhum");
    }

    private static string[] EnvLines(PackageFolder folder) => File.ReadAllLines(folder.EnvFile);

    private static string[] Files(PackageFolder folder) => Directory.GetFileSystemEntries(folder.Deploy);

    [GeneratedRegex("^[0-9a-fA-F]{64}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Password();
}
