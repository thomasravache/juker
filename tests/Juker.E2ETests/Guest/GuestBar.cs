using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Guest;

/// <summary>Um bar novo, com a TV de mentira tocando a primeira das duas músicas da casa e "Evidências" para pedir, de um artista só dele.</summary>
internal sealed class GuestBar
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";

    private readonly AspireAppFixture _app;
    private readonly TestTv _tv;
    private Guid _playing;

    private GuestBar(AspireAppFixture app, string slug, TestTv tv)
    {
        _app = app;
        _tv = tv;
        Slug = slug;
    }

    public string Slug { get; }

    public string Name => $"Bar {Slug}";

    /// <summary>O artista das músicas deste bar: o catálogo é um só para todos.</summary>
    public string Artist => ArtistOf(Slug);

    /// <summary>A sugestão da casa que dá para pedir.</summary>
    public string Suggestion => SuggestionOf(Slug);

    /// <summary>A música da casa que toca, uma palavra só, comprida demais para caber numa linha do celular.</summary>
    public string HouseTitle => HouseTitleOf(Slug);

    /// <summary>Os 4 números que a TV mostra.</summary>
    public string Code { get; private set; } = "";

    public Uri Address => new(_app.HostUrl, $"/b/{Slug}");

    /// <param name="moreSuggestions">Quantas sugestões da casa além da <see cref="Suggestion"/>, para a lista ficar comprida.</param>
    public static async Task<GuestBar> CreateAsync(AspireAppFixture app, int moreSuggestions = 0)
    {
        var ct = TestContext.Current.CancellationToken;
        var slug = RandomNumberGenerator.GetString(Letters, 10);
        await RunAsync(app, ["venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300"]);
        string[] sheet =
        [
            "titulo;artista;tipo;youtube;duracao;casa",
            Line(HouseTitleOf(slug), slug, house: true),
            Line(SuggestionOf(slug), slug, house: true),
            .. Enumerable.Range(1, moreSuggestions).Select(number => Line($"Outra {number}", slug, house: true)),
            Line("Evidências", slug, house: false),
        ];
        await RunAsync(app, ["import-catalog", "--file", "-", "--venue", slug], string.Join('\n', sheet));
        var bar = new GuestBar(app, slug, await app.Control.ConnectTvAsync(slug, ct));
        bar.Hear(await bar._tv.SyncAsync(new TvBeat(), ct));
        return bar;
    }

    /// <summary>A TV diz que a música de agora está em 5 s.</summary>
    public async Task SpeakAsync() =>
        Hear(await _tv.SyncAsync(new TvBeat(_playing, "playing", Position: 5, Played: 5), TestContext.Current.CancellationToken));

    /// <summary>A TV avisa que a música de agora acabou, 5 s depois: antes disso o servidor ignora o fim.</summary>
    public async Task FinishSongAsync()
    {
        await _app.Control.AdvanceClockAsync(TimeSpan.FromSeconds(5));
        Hear(await _tv.SyncAsync(new TvBeat(_playing, "ended"), TestContext.Current.CancellationToken));
    }

    private void Hear(TvAnswer answer)
    {
        answer.Now.Should().NotBeNull("a TV sempre tem o que tocar neste bar");
        _playing = answer.Now.RequestId;
        Code = answer.Code;
    }

    private static string ArtistOf(string slug) => $"Banda {slug}";

    private static string SuggestionOf(string slug) => $"Casa {slug}";

    private static string HouseTitleOf(string slug) => $"Comprido{string.Concat(Enumerable.Repeat(slug, 5))}";

    private static string Line(string title, string slug, bool house) =>
        $"{title};{ArtistOf(slug)};clipe;{RandomNumberGenerator.GetString(Letters, 11)};3:00;{(house ? "sim" : "")}";

    private static async Task RunAsync(AspireAppFixture app, string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
    }
}
