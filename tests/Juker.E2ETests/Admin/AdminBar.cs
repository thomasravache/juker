using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Admin;

/// <summary>Um bar novo, com três músicas na playlist da casa, nove para pedir e a Ana na equipe.</summary>
internal sealed partial class AdminBar
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string Header = "titulo;artista;tipo;youtube;duracao;casa";

    private readonly TestControlClient _control;
    private readonly string _slug;
    private TestTv? _tv;

    private AdminBar(TestControlClient control, string slug, string password)
    {
        _control = control;
        _slug = slug;
        Password = password;
    }

    /// <summary>O usuário é um só para todos os bares: por isso leva o nome do bar.</summary>
    public string UserName => $"ana-{_slug}";

    /// <summary>A senha que o comando mostrou.</summary>
    public string Password { get; }

    public string Name => $"Bar {_slug}";

    /// <summary>O caminho do bar no celular do cliente.</summary>
    public string Path => $"/b/{_slug}";

    /// <summary>As da casa, na ordem da playlist.</summary>
    public IReadOnlyList<string> House => [.. Enumerable.Range(1, 3).Select(number => $"Casa {number} {_slug}")];

    /// <summary>O título da música para pedir com este número, de 1 a 8.</summary>
    public string P(int number) => $"Pedido {number} {_slug}";

    /// <summary>O título da nona música para pedir, uma palavra só, comprida como o nome do artista dela.</summary>
    public string LongTitle => $"Comprido{string.Concat(Enumerable.Repeat(_slug, 8))}";

    public static async Task<AdminBar> CreateAsync(AspireAppFixture app)
    {
        var slug = RandomNumberGenerator.GetString(Letters, 10);
        await RunAsync(app.Control, ["venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300"]);
        var (_, password) = await AddStaffAsync(app.Control, slug, "Ana");
        var bar = new AdminBar(app.Control, slug, password);
        string[] sheet =
        [
            Header,
            .. bar.House.Select(title => Line(title, "sim")),
            .. Enumerable.Range(1, 8).Select(number => Line(bar.P(number), "")),
            Line(bar.LongTitle, "", artist: $"Banda{bar.LongTitle}"),
        ];
        await RunAsync(app.Control, ["import-catalog", "--file", "-", "--venue", slug], string.Join('\n', sheet));
        return bar;
    }

    /// <summary>Importa mais músicas para pedir, com os códigos que o teste escolheu.</summary>
    public Task AddSongsAsync(params (string Title, string VideoId)[] songs) => RunAsync(
        _control,
        ["import-catalog", "--file", "-", "--venue", _slug],
        string.Join('\n', [Header, .. songs.Select(song => $"{song.Title};Banda Juker;clipe;{song.VideoId};3:00;")]));

    /// <summary>Põe mais uma pessoa na equipe e devolve o usuário e a senha dela.</summary>
    public Task<(string UserName, string Password)> AddStaffAsync(string name) => AddStaffAsync(_control, _slug, name);

    /// <summary>Muda quantos votos contra tiram uma música da fila.</summary>
    public Task SetVotesToRemoveAsync(int votes) => RunAsync(_control, ["venue", "--slug", _slug, "--votes-to-remove", $"{votes}"]);

    /// <summary>A TV de mentira fala, com este problema ou nenhum. Na primeira vez, conecta antes.</summary>
    public async Task SpeakAsync(string? problem = null)
    {
        var ct = TestContext.Current.CancellationToken;
        _tv ??= await _control.ConnectTvAsync(_slug, ct);
        await _tv.SyncAsync(new TvBeat(Problem: problem), ct);
    }

    /// <summary>Um aparelho novo da comanda pede a música deste número.</summary>
    public Task RequestAsync(int comanda, int number) => RequestAsync(comanda, P(number));

    /// <summary>Um aparelho novo da comanda pede a música com este título.</summary>
    public Task RequestAsync(int comanda, string title) =>
        _control.AddRequestAsync(_slug, comanda, title, TestContext.Current.CancellationToken);

    private static async Task<(string UserName, string Password)> AddStaffAsync(TestControlClient control, string slug, string name)
    {
        var userName = $"{name.ToLowerInvariant()}-{slug}";
        var staff = await RunAsync(control, ["staff", "--venue", slug, "--user", userName, "--name", name]);
        var password = PasswordLine().Match(staff).Groups["password"].Value;
        password.Should().NotBeEmpty("o comando staff mostra a senha gerada");
        return (userName, password);
    }

    private static string Line(string title, string house, string artist = "Banda Juker") =>
        $"{title};{artist};clipe;{RandomNumberGenerator.GetString(Letters, 11)};3:00;{house}";

    private static async Task<string> RunAsync(TestControlClient control, string[] args, string input = "")
    {
        var result = await control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "\"{0}\" tem de dar certo. Erros:\n{1}", args[0], result.Error);
        return result.Output;
    }

    [GeneratedRegex(@"^Senha: (?<password>\S+)", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex PasswordLine();
}
