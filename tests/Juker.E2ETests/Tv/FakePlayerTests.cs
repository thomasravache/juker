using System.Diagnostics;
using System.Text.Json;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>O player falso numa página mínima, sem o Juker e sem a tela da TV.</summary>
[Trait("Category", "E2E")]
public sealed class FakePlayerTests(PlaywrightFixture browsers) : IClassFixture<PlaywrightFixture>
{
    private const int Unavailable = 150;

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Video_normal_toca_do_ponto_pedido_ate_o_fim_e_o_metodo_so_existe_depois_do_onReady()
    {
        var video = FakePlayer.VideoId(seconds: 11);
        var (fake, page) = await OpenAsync();

        // Dado o player aberto, mudo, sem nenhum vídeo
        await page.WaitForAsync("onReady");
        (await page.HadMethodsBeforeReadyAsync()).Should().BeFalse();
        (await fake.GetStateAsync()).Should().Be(new FakePlayerState(null, -1, 0, Muted: true, Volume: 20));

        // Quando o som é ligado e o vídeo carrega aos 9,5 s, então toca do ponto-chave de antes até o fim
        await page.RunAsync("player.unMute(); player.setVolume(100);");
        await page.LoadAsync(video, 9.5);
        await page.WaitForAsync("onStateChange 0");
        (await page.EventsAsync()).Should().Equal("onReady", "onStateChange 3", "onStateChange 1", "onStateChange 0");
        (await page.ReadAsync()).Should().Be(new PlayerReading(0, 11, video));
        (await fake.GetStateAsync()).Should().Be(new FakePlayerState(video, 0, 11, Muted: false, Volume: 100));
        (await fake.GetLoadsAsync()).Should().Equal(video);
        (await page.SamplesAsync(video, state: 1)).Should().NotBeEmpty()
            .And.BeInAscendingOrder().And.OnlyContain(position => position >= 9 && position < 11);
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Video_recusado_da_o_erro_150_e_nunca_toca()
    {
        var refused = FakePlayer.VideoId(FakeVideo.Refused);
        var (_, page) = await OpenAsync();
        await page.WaitForAsync("onReady");
        await page.LoadAsync(refused);
        await page.WaitForAsync($"onError {Unavailable}");

        // Nem quando a página insiste
        await page.RunAsync("player.playVideo();");
        await page.LoadAsync(FakePlayer.VideoId());
        await page.WaitForAsync("onStateChange 1");
        (await page.EventsAsync()).Should().Equal("onReady", $"onError {Unavailable}", "onStateChange 3", "onStateChange 1");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Pausar_continuar_parar_acabar_e_dar_erro_quando_o_teste_manda()
    {
        var video = FakePlayer.VideoId();
        var (fake, page) = await OpenAsync();
        await page.WaitForAsync("onReady");
        await page.LoadAsync(video);
        await page.WaitForAsync("onStateChange 1");
        await page.RunAsync("player.pauseVideo();");
        await page.WaitForAsync("onStateChange 2");
        await page.RunAsync("player.playVideo();");
        await page.WaitForAsync("onStateChange 1", times: 2);

        // O fim que o teste pede é na hora
        await fake.EndVideoAsync();
        (await page.ReadAsync()).Should().Be(new PlayerReading(0, 180, video));

        // Pausar o que acabou não muda nada; tocar recomeça
        await page.RunAsync("player.pauseVideo(); player.playVideo();");
        await page.WaitForAsync("onStateChange 1", times: 3);
        (await fake.GetStateAsync())!.Position.Should().BeLessThan(2);
        await page.RunAsync("player.stopVideo();");
        await page.WaitForAsync("onStateChange 5");

        // Sem vídeo tocando não há o que acabar
        await fake.Awaiting(player => player.EndVideoAsync()).Should().ThrowAsync<PlaywrightException>();

        // E o erro que o teste pede para o vídeo
        await page.LoadAsync(video);
        await page.WaitForAsync("onStateChange 1", times: 4);
        await fake.FailAsync(153);
        (await fake.GetStateAsync())!.IsPlaying.Should().BeFalse();
        (await page.EventsAsync()).Should().Equal(
            "onReady",
            "onStateChange 3", "onStateChange 1", "onStateChange 2", "onStateChange 3", "onStateChange 1", "onStateChange 0",
            "onStateChange 3", "onStateChange 1", "onStateChange 5",
            "onStateChange -1", "onStateChange 3", "onStateChange 1", "onStateChange -1", "onError 153");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-02")]
    public async Task Video_que_trava_para_na_metade_e_recarregado_vai_ate_o_fim()
    {
        var video = FakePlayer.VideoId(FakeVideo.Stalls, seconds: 4);
        var (fake, page) = await OpenAsync();
        await page.WaitForAsync("onReady");
        await page.LoadAsync(video);
        await page.WaitForAsync("onStateChange 3", times: 2);
        (await fake.GetStateAsync()).Should().BeEquivalentTo(new { State = 3, Position = 2.0 });

        // Tocar não o destrava
        await page.RunAsync("player.playVideo();");
        await page.WaitForAsync("onStateChange 3", times: 3);
        (await fake.GetStateAsync()).Should().BeEquivalentTo(new { Position = 2.0 });

        // Nem uma página nova esquece que ele já foi carregado
        await page.OpenAsync();
        await page.WaitForAsync("onReady");
        await page.LoadAsync(video, 2);
        await page.WaitForAsync("onStateChange 0");
        (await page.EventsAsync()).Should().Equal("onReady", "onStateChange 3", "onStateChange 1", "onStateChange 0");
        (await fake.GetLoadsAsync()).Should().Equal(video, video);
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-02")]
    public async Task Fim_repetido_vem_por_1_s_com_o_endereco_do_video_novo_e_depois_ele_toca()
    {
        var before = FakePlayer.VideoId();
        var repeats = FakePlayer.VideoId(FakeVideo.RepeatsEnd, seconds: 30);
        var (fake, page) = await OpenAsync();
        await page.WaitForAsync("onReady");
        await page.LoadAsync(before);
        await page.WaitForAsync("onStateChange 1");
        await fake.EndVideoAsync();

        await page.LoadAsync(repeats);
        await page.WaitForAsync("onStateChange 1", times: 2);
        (await page.EventsAsync()).Should().Equal(
            "onReady", "onStateChange 3", "onStateChange 1", "onStateChange 0", "onStateChange 0", "onStateChange 3", "onStateChange 1");

        // O fim já leva o endereço novo, com a posição do anterior; tocando, a dele
        (await page.SamplesAsync(repeats, state: 0)).Should().HaveCountGreaterThan(3).And.OnlyContain(position => position == 180);
        (await page.SamplesAsync(repeats, state: 1)).Should().OnlyContain(position => position < 2);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData(null)]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Som_bloqueado_so_toca_depois_de_uma_tecla_ou_clique_e_dali_em_diante_sempre(string? key)
    {
        var video = FakePlayer.VideoId();
        var (fake, page) = await OpenAsync(FakePlayerMode.SoundBlocked);
        await page.WaitForAsync("onReady");
        await page.LoadAsync(video);
        await page.WaitForAsync("onAutoplayBlocked");
        await page.RunAsync("player.playVideo();");
        await page.WaitForAsync("onAutoplayBlocked", times: 2);

        // Dado o gesto, só ele não faz tocar: a página tem de pedir
        await page.TouchAsync(key);
        (await fake.GetStateAsync())!.IsPlaying.Should().BeFalse();
        await page.RunAsync("player.playVideo();");
        await page.WaitForAsync("onStateChange 1");

        // E, recarregada a página, toca sem gesto
        await page.OpenAsync();
        await page.WaitForAsync("onReady");
        await page.LoadAsync(video);
        await page.WaitForAsync("onStateChange 1");
        (await page.EventsAsync()).Should().NotContain("onAutoplayBlocked");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Video_recusado_com_o_som_bloqueado_avisa_o_bloqueio_e_depois_o_erro()
    {
        var (_, page) = await OpenAsync(FakePlayerMode.SoundBlocked);
        await page.WaitForAsync("onReady");
        await page.LoadAsync(FakePlayer.VideoId(FakeVideo.Refused));
        await page.WaitForAsync($"onError {Unavailable}");
        (await page.EventsAsync()).Should().Equal("onReady", "onAutoplayBlocked", $"onError {Unavailable}");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Player_que_nunca_abre_carrega_o_script_e_nao_da_o_onReady()
    {
        // Dado um que abre, para saber quanto ele demora
        var started = Stopwatch.GetTimestamp();
        var (_, ready) = await OpenAsync();
        await ready.WaitForAsync("onReady");
        var needed = Stopwatch.GetElapsedTime(started);

        // Quando o outro passa do mesmo tempo, então o script chegou e o iframe está lá, mas nada foi avisado
        started = Stopwatch.GetTimestamp();
        var (fake, page) = await OpenAsync(FakePlayerMode.NeverOpens);
        await page.WaitForFrameAsync();
        await Waiting.UntilAsync("o tempo de abrir passa", () => Task.FromResult(Stopwatch.GetElapsedTime(started) > needed + needed));
        (await page.EventsAsync()).Should().BeEmpty();
        (await fake.GetStateAsync()).Should().BeNull();
        (await page.HadMethodsBeforeReadyAsync()).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Origem_errada_nao_abre_e_nada_sai_para_a_internet()
    {
        var (_, page) = await OpenAsync(origin: "http://outro.exemplo");
        await page.WaitForFrameAsync();
        (await page.FetchAsync("https://www.youtube.com/watch")).Should().Be("barrado");
        (await page.FetchAsync("https://i.ytimg.com/vi/x/default.jpg")).Should().Be("barrado");
        (await page.FetchAsync("http://localhost.exemplo/")).Should().Be("barrado");
        (await page.FetchAsync(PlayerPage.Address)).Should().Be("passou");
        (await page.EventsAsync()).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public void Codigo_tem_11_letras_e_diz_o_modo_e_os_segundos()
    {
        FakePlayer.VideoId().Should().MatchRegex("^nor180-[a-z]{4}$");
        FakePlayer.VideoId(FakeVideo.Normal, 12).Should().MatchRegex("^nor012-[a-z]{4}$");
        FakePlayer.VideoId(FakeVideo.Refused, 9).Should().MatchRegex("^blq009-[a-z]{4}$");
        FakePlayer.VideoId(FakeVideo.Stalls, 40).Should().MatchRegex("^trv040-[a-z]{4}$");
        FakePlayer.VideoId(FakeVideo.RepeatsEnd, 30).Should().MatchRegex("^rep030-[a-z]{4}$");
        FakePlayer.VideoId().Should().NotBe(FakePlayer.VideoId());
    }

    private async Task<(FakePlayer Fake, PlayerPage Page)> OpenAsync(FakePlayerMode mode = FakePlayerMode.Ready, string? origin = null)
    {
        var page = await browsers.NewTvPageAsync();
        var fake = await FakePlayer.InstallAsync(page, mode);
        var player = new PlayerPage(page, origin);
        await player.OpenAsync();
        return (fake, player);
    }
}
