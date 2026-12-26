using AwesomeAssertions;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Rehearsal;

/// <summary>
/// "Sexta-feira": uma noite inteira na TV, no painel e em quatro celulares, passo a passo como a tabela da seção 6 da SPEC-0036.
/// </summary>
[Trait("Category", "E2E")]
public sealed class FridayNightTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>, IAsyncLifetime
{
    private const string Blocked =
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.";

    private const string TooMany =
        "Sua comanda já tem 3 músicas esperando. Quando uma tocar, dá para pedir outra. Não foi você? Fale com a equipe do bar.";

    private const string EntryEnded =
        "Sua entrada acabou e os pedidos saíram da fila. Digite a comanda e o código da TV para entrar de novo.";

    private const string PausedByBar = "A música está pausada pelo bar.";
    private const string RemovedByBar = "O bar tirou.";
    private const string SkippedByBar = "O bar pulou.";
    private const string Failed = "O vídeo não tocou. Pode pedir outra.";
    private const string Ban = "Não tocar mais aqui";
    private const string Restart = "Recomeçar a fila";

    private static readonly TimeSpan CleanUpLimit = TimeSpan.FromSeconds(30);

    private static readonly BarSong P1 = Song("Aurora");
    private static readonly BarSong P2 = Song("Cometa");
    private static readonly BarSong P3 = Song("Girassol");
    private static readonly BarSong P4 = Song("Neblina", FakeVideo.Refused);
    private static readonly BarSong P5 = Song("Pandeiro");
    private static readonly BarSong P6 = Song("Horizonte");
    private static readonly BarSong P7 = Song("Esquina");
    private static readonly BarSong P8 = Song("Farol");
    private static readonly BarSong C1 = Song("Jangada") with { IsHouse = true };
    private static readonly BarSong C2 = Song("Lamparina") with { IsHouse = true };
    private static readonly BarSong C3 = Song("Moinho") with { IsHouse = true };
    private static readonly BarSong[] House = [C1, C2, C3];

    private readonly List<Turn> _turns = [];
    private BarTv _tv = null!;
    private BarPanel _panel = null!;
    private Phone _ana = null!;
    private Phone _beto = null!;
    private Phone _carla = null!;
    private Phone _davi = null!;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Passando ou falhando, a classe seguinte começa às 20:00, e não perto da virada.</summary>
    public async ValueTask DisposeAsync() => await app.Control.AdvanceClockToAsync(new TimeOnly(20, 0)).WaitAsync(CleanUpLimit);

    [Fact]
    [Trait("Spec", "SPEC-0036:E2E-01")]
    public async Task Noite_inteira_nas_tres_telas_com_a_ordem_justa_ate_a_virada()
    {
        using var journey = new Journey();
        var bar = await RehearsalBar.CreateAsync(app, "gil", C1, C2, C3, P1, P2, P3, P4, P5, P6, P7, P8);

        journey.Step("1: a TV, o painel e os quatro celulares entram");
        await OpenAsync(bar, journey.Token);
        await ShouldShowAsync(C1, BarTv.House);

        journey.Step("2: os oito pedidos");
        await RequestAllAsync();
        await ShouldShowAsync(C1, BarTv.House, P1, P4, P6, P2, P5, P7, P3, P8);

        await PlayInTurnsAsync(journey);
        await ObeyTheManagerAsync(journey);

        journey.Step("11: P8 acaba");
        await FinishSongAsync();
        var house = await _tv.ShouldPlayHouseAsync(House);
        await ShouldShowAsync(house, BarTv.House);
        await ShouldHaveBeenFairAsync(house);

        journey.Step("12: a noite vira");
        await TurnTheNightAsync(bar);
        await StartOverAsync(journey, bar);
        _tv.Tab.Traffic.Problems.Should().BeEmpty("a página da TV passou a noite sem erro");
    }

    private static BarSong Song(string word, FakeVideo video = FakeVideo.Normal) =>
        new(RehearsalBar.Titled(word), FakePlayer.VideoId(video));

    private static string Requested(string comanda) => $"Pedido da comanda {comanda}";

    /// <summary>Os passos 3 a 7: cada comanda na sua vez, e o vídeo que falha não gasta a dela.</summary>
    private async Task PlayInTurnsAsync(Journey journey)
    {
        journey.Step("3: C1 acaba");
        await FinishSongAsync();
        await ShouldStartAsync(P1, "12", P4, P6, P2, P5, P7, P3, P8);

        journey.Step("4: P1 acaba e o player recusa P4");
        await FinishSongAsync();
        await ShouldStartAsync(P5, "7", P6, P2, P7, P3, P8);
        await _carla.ShouldReadAsync(P4, Failed);

        journey.Step("5: P5 toca 5 s, e P4 sai da busca");
        await _tv.Tab.UntilBeatAsync("a TV conta que P5 tocou 5 s", beat => beat.Played >= 5);
        await _tv.UntilHeardAsync();
        await _carla.ShouldNotFindAsync(P4);
        await _carla.Inside.OpenQueueAsync();
        await ShouldShowAsync(P5, Requested("7"), P6, P2, P7, P3, P8);

        journey.Step("6: gil pausa e continua");
        await PauseAndResumeAsync();
        await ShouldShowAsync(P5, Requested("7"), P6, P2, P7, P3, P8);

        journey.Step("7: P5 acaba");
        await FinishSongAsync();
        await ShouldStartAsync(P6, "30", P2, P7, P3, P8);
    }

    /// <summary>Os passos 8 a 10: pular, tirar do bar e bloquear.</summary>
    private async Task ObeyTheManagerAsync(Journey journey)
    {
        journey.Step("8: gil pula P6");
        await _panel.Now.PressAsync(_panel.Now.Button("Pular"));
        await ShouldStartAsync(P2, "12", P7, P3, P8);
        await _davi.ShouldReadAsync(P6, SkippedByBar);

        journey.Step("9: gil não quer mais P7");
        await _panel.Now.AskAsync(_panel.Now.Button(Ban, _panel.Now.RowOf(P7.Title)), $"Tirar “{P7.Title}” do Juker neste bar?");
        await _panel.Now.ConfirmAsync(Ban);
        await _tv.UntilHeardAsync();
        await ShouldShowAsync(P2, Requested("12"), P8, P3);
        await _davi.ShouldReadAsync(P7, RemovedByBar);

        journey.Step("10: gil bloqueia a comanda 12");
        await BlockAsync();
    }

    /// <summary>Os passos 13 a 15: a noite seguinte, até gil recomeçar a fila.</summary>
    private async Task StartOverAsync(Journey journey, RehearsalBar bar)
    {
        journey.Step("13: Ana entra de novo e pede P3");
        await _ana.EnterAgainAsync(await _tv.ReadCodeAsync());
        await _ana.ShouldNotFindAsync(P7);
        await _ana.RequestAsync(P3, 1);
        var house = await _tv.ShouldPlayHouseAsync(House);
        await _panel.ShouldShowAsync(house.Title, BarTv.House, P3);
        var loads = await _tv.Tab.Player.GetLoadsAsync();

        journey.Step("14: gil remove o pedido da Ana");
        await _panel.Now.PressAsync(_panel.Now.Button("Remover", _panel.Now.RowOf(P3.Title)));
        await _ana.ShouldReadAsync(P3, RemovedByBar);
        await _ana.ShouldListNextAsync();
        await _panel.ShouldShowAsync(house.Title, BarTv.House);

        journey.Step("15: gil recomeça a fila");
        await _panel.Now.AskAsync(_panel.Now.Button(Restart), "Tirar todos os pedidos e pedir o código da TV de novo a todos?");
        await _panel.Now.ConfirmAsync(Restart);
        await ShouldBeOutAsync(_ana, bar);
        await Expect(_ana.Entry.Shown(EntryEnded)).ToBeVisibleAsync();
        await _tv.UntilHeardAsync();
        await _tv.ShouldPlayAsync(house, BarTv.House);
        await _panel.ShouldShowAsync(house.Title, BarTv.House);
        (await _tv.Tab.Player.GetLoadsAsync()).Should().Equal(loads, "a música da casa continua");
    }

    private async Task OpenAsync(RehearsalBar bar, CancellationToken cancellationToken)
    {
        _tv = await BarTv.ConnectAsync(await browsers.NewTvPageAsync(), bar, cancellationToken);
        _panel = await BarPanel.SignInAsync(await browsers.NewAdminPageAsync(mobile: false), bar);
        await _tv.ShouldPlayAsync(C1, BarTv.House);
        var code = await _tv.ReadCodeAsync();
        _ana = await EnterAsync("12");
        _beto = await EnterAsync("12");
        _carla = await EnterAsync("7");
        _davi = await EnterAsync("30");

        async Task<Phone> EnterAsync(string comanda)
        {
            var phone = new Phone(await browsers.NewGuestPageAsync(BrowserKind.Chromium), comanda);
            await phone.EnterAsync(bar, code);
            await phone.Inside.OpenQueueAsync();
            return phone;
        }
    }

    private async Task RequestAllAsync()
    {
        await _ana.RequestAsync(P1, 1);
        await _beto.RequestAsync(P2, 2);
        await _ana.RequestAsync(P3, 3);
        await _carla.RequestAsync(P4, 2);
        await _carla.RequestAsync(P5, 4);
        await _davi.RequestAsync(P6, 3);
        await _davi.RequestAsync(P7, 6);
        await _davi.RequestAsync(P8, 8);

        await _beto.RequestAsync(C2);
        await Expect(_beto.Search.Shown(TooMany)).ToBeVisibleAsync();
        await _beto.Inside.OpenQueueAsync();
    }

    /// <summary>A música que toca acaba agora. O servidor ignora o fim que chega antes de 5 s dela.</summary>
    private async Task FinishSongAsync()
    {
        await app.Control.AdvanceClockAsync(TimeSpan.FromSeconds(5));
        await _tv.Tab.Player.EndVideoAsync();
    }

    /// <summary>A TV começa este pedido, as três telas o mostram, e a história guarda quem esperava, lido no celular do Davi.</summary>
    private async Task ShouldStartAsync(BarSong song, string comanda, params BarSong[] next)
    {
        await ShouldShowAsync(song, Requested(comanda), next);
        _turns.Add(new Turn(song, comanda, await _davi.Inside.ReadWaitingAsync()));
    }

    /// <summary>A TV, o painel e o celular do Davi mostram esta música e estas "Próximas", nesta ordem.</summary>
    private async Task ShouldShowAsync(BarSong song, string who, params BarSong[] next)
    {
        await _tv.ShouldPlayAsync(song, who);
        var badge = who.Replace("Pedido da comanda", "Comanda", StringComparison.Ordinal);
        await _panel.ShouldShowAsync(song.Title, badge, next);
        await _davi.Queue.WaitForNewsAsync();
        await Expect(_davi.Queue.NowPlaying).ToContainTextAsync(song.Title);
        await Expect(_davi.Queue.NowPlaying).ToContainTextAsync(badge);
        await _davi.ShouldListNextAsync(next);
        if (next.Length == 0)
        {
            await Expect(_davi.Queue.Shown("A fila está vazia. Peça a primeira!")).ToBeVisibleAsync();
        }
    }

    private async Task PauseAndResumeAsync()
    {
        Phone[] phones = [_ana, _beto, _carla, _davi];
        await _panel.Now.PressAsync(_panel.Now.Button("Pausar", _panel.Now.NowPlaying));
        await Expect(_tv.Screen.Text(Pages.Tv.TvScreen.Paused)).ToBeVisibleAsync(new() { Timeout = 10_000 });
        await Waiting.UntilAsync("P5 para", async () => await _tv.PlayingAsync([P5]) is null, describe: _tv.Tab.Describe);
        foreach (var phone in phones)
        {
            await phone.Queue.WaitForNewsAsync();
            await Expect(phone.Queue.Shown(PausedByBar)).ToBeVisibleAsync();
        }

        await _panel.Now.PressAsync(_panel.Now.Button("Continuar", _panel.Now.NowPlaying));
        await _tv.Tab.UntilPlayingAsync(P5);
        await Expect(_tv.Screen.Text(Pages.Tv.TvScreen.Paused)).ToBeHiddenAsync();
        foreach (var phone in phones)
        {
            await phone.Queue.WaitForNewsAsync();
            await Expect(phone.Queue.Shown(PausedByBar)).ToHaveCountAsync(0);
        }
    }

    private async Task BlockAsync()
    {
        const string Block = "Bloquear comanda 12";
        await _panel.Now.AskAsync(_panel.Now.Button(Block, _panel.Now.NowPlaying), "Pediram por ela 2 aparelhos.");
        await _panel.Now.ConfirmAsync(Block);
        await ShouldStartAsync(P8, "30");
        await Expect(_panel.Now.Blocked).ToContainTextAsync("12");

        foreach (var phone in new[] { _ana, _beto })
        {
            await phone.Queue.WaitForNewsAsync();
            await Expect(phone.Queue.Shown(Blocked)).ToBeVisibleAsync();

            // A busca acha uma música que os outros podem pedir
            await phone.Inside.OpenSearchAsync();
            await phone.Search.SearchAsync(C2.Title);
            await Expect(phone.Search.SongOf(C2.Title, C2.Artist)).ToBeVisibleAsync();
            await Expect(phone.Search.Shown(Blocked)).ToBeVisibleAsync();
            await Expect(phone.Search.Button("Pedir")).ToHaveCountAsync(0);
            await Expect(phone.Search.Button("Sair")).ToHaveCountAsync(0);
            await phone.Inside.OpenQueueAsync();
        }
    }

    /// <summary>O resultado da noite, pelo que cada comanda lê e pelo que o player da TV recebeu.</summary>
    private async Task ShouldHaveBeenFairAsync(BarSong house)
    {
        foreach (var phone in new[] { _ana, _beto })
        {
            await phone.ShouldReadAsync(P1, "Tocou às ");
            await phone.ShouldReadAsync(P2, SkippedByBar);
            await phone.ShouldReadAsync(P3, RemovedByBar);
            await Expect(phone.Inside.Finished).ToHaveCountAsync(3);
        }

        await _carla.ShouldReadAsync(P5, "Tocou às ");
        await _carla.ShouldReadAsync(P4, Failed);
        await _carla.ShouldListFinishedAsync(P5, P4);
        await _davi.ShouldReadAsync(P8, "Tocou às ");
        await _davi.ShouldReadAsync(P7, RemovedByBar);
        await _davi.ShouldReadAsync(P6, SkippedByBar);
        await _davi.ShouldListFinishedAsync(P8, P7, P6);

        // Cada vídeo foi carregado uma vez só, e P4 é o único que não teve a vez
        (await _tv.Tab.Player.GetLoadsAsync()).Should().Equal(
            new[] { C1, P1, P4, P5, P6, P2, P8, house }.Select(song => song.VideoId));
        _turns.Select(turn => turn.Song).Should().Equal(P1, P5, P6, P2, P8);

        // E ninguém tocou duas seguidas com outra comanda esperando
        _turns.Zip(_turns.Skip(1)).Should().NotContain(pair =>
            pair.First.Comanda == pair.Second.Comanda && pair.First.Waiting.Any(comanda => comanda != pair.Second.Comanda));
    }

    private async Task TurnTheNightAsync(RehearsalBar bar)
    {
        await app.Control.AdvanceClockToAsync(new TimeOnly(6, 1));
        await _tv.UntilHeardAsync();
        foreach (var phone in new[] { _ana, _beto, _carla, _davi })
        {
            await ShouldBeOutAsync(phone, bar);
        }

        var house = await _tv.ShouldPlayHouseAsync(House);
        await _panel.ShouldShowAsync(house.Title, BarTv.House);
    }

    /// <summary>A Fila aberta neste celular vira sozinha a tela Entrar.</summary>
    private static async Task ShouldBeOutAsync(Phone phone, RehearsalBar bar)
    {
        await phone.Queue.WaitForNewsAsync();
        await Expect(phone.Entry.Title).ToBeVisibleAsync(new() { Timeout = 10_000 });
        await Expect(phone.Page).ToHaveURLAsync(bar.Address.ToString());
    }
}
