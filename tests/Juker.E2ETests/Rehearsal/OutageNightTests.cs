using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Rehearsal;

/// <summary>
/// "Noite ruim": o Juker cai duas vezes com a música tocando, e nenhum pedido se perde nem toca de novo (SPEC-0036, seção 6).
/// </summary>
[Trait("Category", "E2E")]
public sealed partial class OutageNightTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>, IAsyncLifetime
{
    private const string NoConnection = "Sem conexão. Tentando de novo…";
    private const double Halfway = 8;

    private static readonly TimeSpan CleanUpLimit = TimeSpan.FromMinutes(2);

    private static readonly BarSong Q1 = Song("Orvalho");
    private static readonly BarSong Q2 = Song("Relento");
    private static readonly BarSong Q3 = Song("Sereno");
    private static readonly BarSong[] House =
        [Song("Quintal") with { IsHouse = true }, Song("Vereda") with { IsHouse = true }, Song("Jasmim") with { IsHouse = true }];

    private bool _isDown;
    private PageNetwork[] _networks = [];
    private BarTv _tv = null!;
    private Phone _ana = null!;
    private Phone _carla = null!;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Se o teste parou no meio, o host volta: as outras classes usam o mesmo.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_isDown)
        {
            await app.StartHostAsync().WaitAsync(CleanUpLimit);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0036:E2E-02")]
    public async Task Duas_quedas_no_meio_da_musica_e_cada_pedido_toca_uma_vez()
    {
        using var journey = new Journey();
        journey.Step("0: os pedidos, e Q1 começa");
        await OpenAsync(await RehearsalBar.CreateAsync(app, "gil", [.. House, Q1, Q2, Q3]), journey.Token);

        await LoseTheEndOfQ1Async(journey);
        await FallAndComeBackAsync(journey);

        journey.Step("5: Q2 e Q3 acabam");
        await FinishSongAsync();
        await ShouldShowAsync(Q3, "12");
        await FinishSongAsync();
        await _tv.ShouldPlayHouseAsync(House);
        await ShouldHavePlayedOnceAsync();
    }

    private static BarSong Song(string word) => new(RehearsalBar.Titled(word), FakePlayer.VideoId());

    /// <summary>Os passos 1 a 3: Q1 acaba com o host parado, e a TV conta isso quando ele volta.</summary>
    private async Task LoseTheEndOfQ1Async(Journey journey)
    {
        journey.Step("1: com Q1 em 0:08, o host para");
        await _tv.UntilPositionAsync(Q1, Halfway);
        await StopHostAsync();
        await Expect(_tv.Screen.Text(TvScreen.Offline)).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await _tv.ShouldPlayAsync(Q1, "Pedido da comanda 12");
        foreach (var phone in new[] { _ana, _carla })
        {
            await phone.UntilShownAsync(NoConnection);
            await Expect(phone.Queue.NowPlaying).ToContainTextAsync(Q1.Title);
            await phone.ShouldListNextAsync(Q2, Q3);
        }

        journey.Step("2: Q1 acaba com o host parado");
        var ending = Stopwatch.GetTimestamp();
        await _tv.Tab.Player.EndVideoAsync();
        await _tv.ShouldPlayHouseAsync(House, seconds: 20);
        Stopwatch.GetElapsedTime(ending).TotalSeconds.Should().BeGreaterThan(9, "a TV espera 10 s antes da reserva");
        await Expect(_tv.Screen.Text(TvScreen.Offline)).ToBeVisibleAsync();

        journey.Step("3: o host volta");
        await CutNetworkAsync();
        await StartHostAsync();
        await RestoreNetworkAsync();
        await ShouldShowAsync(Q2, "7", Q3);
        await Expect(_tv.Screen.Text(TvScreen.Offline)).ToBeHiddenAsync();
        await _ana.ShouldReadAsync(Q1, "Tocou às ");
        await Expect(_ana.Queue.Mine.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(1);
        await Expect(_ana.Queue.Mine.GetByRole(AriaRole.Listitem).Filter(new() { HasText = Q3.Title })).ToContainTextAsync("1ª");
    }

    /// <summary>O passo 4: a segunda queda não mexe no vídeo que toca.</summary>
    private async Task FallAndComeBackAsync(Journey journey)
    {
        journey.Step("4: com Q2 em 0:08, o host para e volta");
        await _tv.UntilPositionAsync(Q2, Halfway);
        var loads = await _tv.Tab.Player.GetLoadsAsync();
        await CutNetworkAsync();
        await StopHostAsync();
        await StartHostAsync();
        await RestoreNetworkAsync();
        await _tv.UntilHeardAsync();
        (await _tv.Tab.Player.GetLoadsAsync()).Should().Equal(loads, "Q2 continua de onde estava");
        (await _tv.Tab.Player.GetStateAsync())!.Position.Should().BeGreaterThan(Halfway);
        await ShouldShowAsync(Q2, "7", Q3);
    }

    /// <summary>A TV e os dois celulares abertos, os três pedidos feitos e Q1 no ar.</summary>
    private async Task OpenAsync(RehearsalBar bar, CancellationToken cancellationToken)
    {
        _tv = await BarTv.ConnectAsync(await browsers.NewTvPageAsync(), bar, cancellationToken);
        await _tv.ShouldPlayHouseAsync(House);
        var code = await _tv.ReadCodeAsync();
        _ana = await EnterAsync("12");
        _carla = await EnterAsync("7");
        await _ana.RequestAsync(Q1, 1);
        await _carla.RequestAsync(Q2, 2);
        await _ana.RequestAsync(Q3, 3);
        await FinishSongAsync();
        await ShouldShowAsync(Q1, "12", Q2, Q3);
        await _ana.MarkPageAsync();
        await _carla.MarkPageAsync();
        _networks = [new PageNetwork(_tv.Tab.Page), new PageNetwork(_ana.Page), new PageNetwork(_carla.Page)];

        async Task<Phone> EnterAsync(string comanda)
        {
            var phone = new Phone(await browsers.NewGuestPageAsync(BrowserKind.Chromium), comanda);
            await phone.EnterAsync(bar, code);
            return phone;
        }
    }

    /// <summary>A música que toca acaba agora. O servidor ignora o fim que chega antes de 5 s dela.</summary>
    private async Task FinishSongAsync()
    {
        await app.Control.AdvanceClockAsync(TimeSpan.FromSeconds(5));
        await _tv.Tab.Player.EndVideoAsync();
    }

    /// <summary>A TV e os dois celulares mostram este pedido e estas "Próximas".</summary>
    private async Task ShouldShowAsync(BarSong song, string comanda, params BarSong[] next)
    {
        await _tv.ShouldPlayAsync(song, $"Pedido da comanda {comanda}", seconds: 15);
        foreach (var phone in new[] { _ana, _carla })
        {
            await phone.Queue.WaitForNewsAsync();
            await Expect(phone.Queue.NowPlaying).ToContainTextAsync(song.Title);
            await phone.ShouldListNextAsync(next);
        }
    }

    private async Task StopHostAsync()
    {
        _isDown = true;
        await app.StopHostAsync();
    }

    private async Task StartHostAsync()
    {
        await app.StartHostAsync();
        _isDown = false;
    }

    // Até o relógio do host que sobe ser acertado, uma pergunta chegaria com a hora errada
    private Task CutNetworkAsync() => Task.WhenAll(_networks.Select(network => network.CutAsync()));

    private Task RestoreNetworkAsync() => Task.WhenAll(_networks.Select(network => network.RestoreAsync()));

    private async Task ShouldHavePlayedOnceAsync()
    {
        await _ana.ShouldReadAsync(Q1, "Tocou às ");
        await _ana.ShouldReadAsync(Q3, "Tocou às ");
        await _ana.ShouldListFinishedAsync(Q3, Q1);
        await _ana.ShouldListNextAsync();
        await _carla.ShouldReadAsync(Q2, "Tocou às ");
        await _carla.ShouldListFinishedAsync(Q2);

        // Ninguém entrou de novo, e a página da TV é a mesma desde a conexão
        await _ana.ShouldBeSamePageAsync();
        await _carla.ShouldBeSamePageAsync();
        _tv.Tab.Traffic.Pages.Should().Be(2, "a conexão e a tela");

        // O player recebeu cada pedido uma vez, na ordem da fila
        var requested = new[] { Q1, Q2, Q3 }.Select(song => song.VideoId).ToArray();
        (await _tv.Tab.Player.GetLoadsAsync()).Where(requested.Contains).Should().Equal(requested);

        // E a hora de teste sobreviveu às duas quedas: Q1 e Q3 acabaram com minutos de diferença, e não horas
        var (first, last) = (await ReadTimeAsync(Q1), await ReadTimeAsync(Q3));
        (last - first).Should().BeLessThan(TimeSpan.FromMinutes(6), "o relógio do servidor continua de onde estava");
    }

    // A hora de "Tocou às 20h07.". A diferença entre duas já conta a volta da meia-noite.
    private async Task<TimeOnly> ReadTimeAsync(BarSong song)
    {
        var time = Ending().Match(await _ana.Inside.FinishedOf(song.Title).InnerTextAsync()).Groups["time"].Value;
        return TimeOnly.ParseExact(time, "H'h'mm", CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"Tocou às (?<time>\d{1,2}h\d{2})\.", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Ending();
}
