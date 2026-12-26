using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>Um bar novo, com a Ana na equipe e estas músicas no catálogo, preparado pelos comandos de administração.</summary>
internal sealed partial class TvBar
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";

    private readonly AspireAppFixture _app;
    private readonly string _password;

    private TvBar(AspireAppFixture app, string slug, string password)
    {
        _app = app;
        _password = password;
        Slug = slug;
    }

    public string Slug { get; }

    public string Name => $"Bar {Slug}";

    /// <summary>O usuário é um só para todos os bares: por isso leva o nome do bar.</summary>
    private string UserName => $"ana-{Slug}";

    /// <summary>O endereço por extenso, como a tela o mostra.</summary>
    public string Address => $"{_app.HostUrl.Authority}/b/{Slug}";

    /// <summary>Um título que só este teste tem.</summary>
    public static string Titled(string title) => $"{title} {RandomNumberGenerator.GetString(Letters, 4)}";

    public static async Task<TvBar> CreateAsync(AspireAppFixture app, params BarSong[] songs)
    {
        var slug = $"tv-{RandomNumberGenerator.GetString(Letters, 10)}";
        await RunAsync(app, ["venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300"]);
        var staff = await RunAsync(app, ["staff", "--venue", slug, "--user", $"ana-{slug}", "--name", "Ana"]);
        var password = PasswordLine().Match(staff).Groups["password"].Value;
        password.Should().NotBeEmpty("o comando staff mostra a senha gerada");
        if (songs.Length > 0)
        {
            var sheet = string.Join('\n', songs.Select(song => song.ToSheetLine()).Prepend(BarSong.SheetHeader));
            await RunAsync(app, ["import-catalog", "--file", "-", "--venue", slug], sheet);
        }

        return new TvBar(app, slug, password);
    }

    /// <summary>Abre <c>/tv</c> nesta página e conecta pelo formulário.</summary>
    public async Task<TvScreen> ConnectAsync(IPage page)
    {
        var connect = new ConnectTvPage(page);
        (await connect.OpenAsync(_app.HostUrl)).Should().Be(200, "/tv abre sem sessão");
        await Assertions.Expect(connect.Heading).ToBeVisibleAsync();
        return await ConnectAsync(connect);
    }

    /// <summary>Conecta pelo formulário que já está aberto.</summary>
    public async Task<TvScreen> ConnectAsync(ConnectTvPage connect)
    {
        var screen = await connect.ConnectAsync(UserName, _password);
        await Assertions.Expect(screen.Text(TvScreen.Credit)).ToBeVisibleAsync();
        return screen;
    }

    public Task<Guid> RequestAsync(int comanda, BarSong song) =>
        _app.Control.AddRequestAsync(Slug, comanda, song.Title, TestContext.Current.CancellationToken);

    public Task<TestTv> ConnectOtherTvAsync() => _app.Control.ConnectTvAsync(Slug, TestContext.Current.CancellationToken);

    private static async Task<string> RunAsync(AspireAppFixture app, string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
        return result.Output;
    }

    [GeneratedRegex("^Senha: (?<password>\\S+)", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex PasswordLine();
}
