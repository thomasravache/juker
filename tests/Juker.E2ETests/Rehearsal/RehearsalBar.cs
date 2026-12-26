using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;

namespace Juker.E2ETests.Rehearsal;

/// <summary>O bar de uma jornada: um novo, criado pelos comandos de administração, ou o que já está no pacote.</summary>
internal sealed partial class RehearsalBar
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string LettersAndNumbers = "abcdefghijklmnopqrstuvwxyz0123456789";

    private RehearsalBar(Uri hostUrl, string slug, string userName, string password)
    {
        HostUrl = hostUrl;
        Slug = slug;
        UserName = userName;
        Password = password;
    }

    public Uri HostUrl { get; }

    public string Slug { get; }

    /// <summary>Usuário não se repete entre bares: por isso leva o nome do bar.</summary>
    public string UserName { get; }

    public string Password { get; }

    /// <summary>A tela Entrar deste bar.</summary>
    public Uri Address => new(HostUrl, $"/b/{Slug}");

    /// <summary>Um título que só esta rodada tem, numa palavra só: a busca por ele não traz outra música.</summary>
    public static string Titled(string word) => word + RandomNumberGenerator.GetString(LettersAndNumbers, 4);

    /// <summary>Um bar novo no AppHost, com comandas 1–300, esta pessoa na equipe e estas músicas.</summary>
    public static async Task<RehearsalBar> CreateAsync(AspireAppFixture app, string manager, params BarSong[] songs)
    {
        var slug = $"ensaio-{RandomNumberGenerator.GetString(Letters, 10)}";
        var userName = $"{manager}-{slug}";
        await RunAsync(app, ["venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300"]);
        var staff = await RunAsync(app, ["staff", "--venue", slug, "--user", userName, "--name", manager]);
        var password = PasswordLine().Match(staff).Groups["password"].Value;
        password.Should().NotBeEmpty("o comando staff mostra a senha gerada");
        string[] sheet = [BarSong.SheetHeader, .. songs.Select(song => song.ToSheetLine())];
        await RunAsync(app, ["import-catalog", "--file", "-", "--venue", slug], string.Join('\n', sheet));
        return new RehearsalBar(app.HostUrl, slug, userName, password);
    }

    /// <summary>O bar que as variáveis dizem, já criado no pacote.</summary>
    public static RehearsalBar Of(JourneyTarget target) => new(target.Address, target.Venue, target.UserName, target.Password);

    private static async Task<string> RunAsync(AspireAppFixture app, string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
        return result.Output;
    }

    [GeneratedRegex(@"^Senha: (?<password>\S+)", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex PasswordLine();
}
