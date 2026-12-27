using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>"Cantar esta" e a busca de karaokê no YouTube pelas telas do cliente (SPEC-0017, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class KaraokeSearchTests(PostgresFixture db)
{
    private static readonly FakeVideo First = new("cantar00001", "Evidências para cantar");
    private static readonly FakeVideo Second = new("cantar00002", "Evidências playback");
    private static readonly FakeVideo Third = new("cantar00003", "Evidências com letra");

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-02")]
    public async Task Cantar_esta_procura_a_versao_da_musica_e_oferece_o_YouTube_quando_o_bar_nao_tem()
    {
        // Dado só o clipe, e o bar que aceita músicas do YouTube
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        await site.ImportAsync([new SheetSong("Fio de Cabelo (Ao Vivo)")]);
        using var phone = await site.EnterAsync(12);

        // Quando a comanda 12 busca e envia o "Cantar esta" como veio na página
        var (action, fields) = (await phone.OpenSearchAsync(karaoke: false, "fio de cabelo")).SendingOf(KaraokePhone.Sing);
        var sent = await phone.SendAsync(action, fields);

        // Então chega a Buscar com o título limpo e o modo ligado
        sent.Status.Should().Be(HttpStatusCode.SeeOther, "a página diz: {0}", sent.Text);
        Uri.UnescapeDataString(sent.Location!).Should().Be("/b/rock/buscar?q=Fio de Cabelo");
        var page = (await phone.GetAsync(sent.Location!)).ShouldBeOk();
        page.SwitchState(KaraokePhone.Mode).Should().Be("true");
        page.ValuesOf("q").Should().NotBeEmpty().And.OnlyContain(value => value == "Fio de Cabelo");
        page.Songs.Should().BeEmpty();
        page.Text.Should().Contain(KaraokePhone.NoVersion).And.NotContain("Não achamos").And.Contain("Restam 5 de 5 buscas nesta noite.");
        page.Buttons.Should().Contain(KaraokePhone.SearchKaraokeOutside).And.NotContain(KaraokePhone.SearchOutside);

        // E, com o YouTube desligado no bar, fica só o texto
        await site.CallAsync(async (IExternalCatalog external, CancellationToken ct) =>
        {
            await external.SetEnabledAsync(site.Rock.Id, enabled: false, ct);
            return true;
        });
        var off = await phone.OpenSearchAsync(karaoke: true, "Fio de Cabelo");
        off.Text.Should().Contain(KaraokePhone.NoVersion).And.NotContain("buscas nesta noite");
        off.Buttons.Should().NotContain(KaraokePhone.SearchKaraokeOutside).And.NotContain(KaraokePhone.SearchOutside);
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-03")]
    public async Task Ligar_e_desligar_o_modo_nao_da_busca_a_mais_no_YouTube()
    {
        // Dado a comanda 12, que buscou 5 vezes trocando de modo a cada uma
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        using var other = await site.EnterAsync(7);
        for (var number = 1; number <= 5; number++)
        {
            await phone.SetKaraokeAsync(on: number % 2 == 1);
            await phone.SearchYouTubeAsync($"música {number}");
        }

        youtube.Searches.Select(search => search["q"])
            .Should().Equal("música 1 karaokê", "música 2", "música 3 karaokê", "música 4", "música 5 karaokê");

        // Quando vem a 6ª, ligada e desligada, então as duas são recusadas sem chamada (AB-03)
        foreach (var isOn in new[] { true, false })
        {
            await phone.SetKaraokeAsync(isOn);
            var refused = await phone.SendAsync("/b/rock/youtube", ("q", "a sexta"));
            refused.Status.Should().Be(HttpStatusCode.TooManyRequests);
            refused.Alerts.Should().Equal("Sua comanda já usou as 5 buscas desta noite. Procure no catálogo do bar.");

            // E a tela que volta é a do modo do aparelho
            refused.SwitchState(KaraokePhone.Mode).Should().Be(isOn ? "true" : "false");
            refused.Text.Should().Contain(isOn ? KaraokePhone.NoVersion : "Não achamos “a sexta” no catálogo do bar.");
            refused.Buttons.Should().Contain(isOn ? KaraokePhone.SearchKaraokeOutside : KaraokePhone.SearchOutside);
        }

        youtube.Searches.Should().HaveCount(5);

        // E a comanda 7 ainda busca
        await other.SetKaraokeAsync(on: true);
        await other.SearchYouTubeAsync("a sexta");
        youtube.Searches.Should().HaveCount(6);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-03")]
    public async Task Texto_curto_no_modo_karaoke_volta_a_Buscar_sem_gastar()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        await phone.SetKaraokeAsync(on: true);

        (await phone.SendAsync("/b/rock/youtube", ("q", "a"))).ShouldGoTo("/b/rock/buscar?q=a");

        youtube.Operations.Should().BeEmpty();
        (await phone.OpenSearchAsync(karaoke: true, "outra")).Text.Should().Contain("Restam 5 de 5 buscas nesta noite.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task O_video_pedido_de_uma_busca_de_karaoke_entra_na_fila_como_karaoke_e_os_outros_ficam_como_estavam()
    {
        // Dado uma busca de karaokê da comanda 12 com três vídeos
        using var youtube = new ScriptedYouTube().Finds("Evidências karaokê", First, Second, Third).Finds("Boate Azul", First);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        await phone.SetKaraokeAsync(on: true);
        var address = await phone.SearchYouTubeAsync("Evidências");
        var results = (await phone.GetAsync(address)).ShouldBeOk();
        results.Text.Should().Contain("“Evidências” no YouTube");
        results.Songs.Should().HaveCount(3);
        var search = KaraokePhone.SearchIn(address);
        results.ValuesOf("busca").Should().Equal(search, search, search);
        var songs = results.ValuesOf("mediaId");

        // Quando ela pede o primeiro pela página
        await RequestAsync(phone, songs[0], search);

        // Então o pedido já nasce Karaokê, e os outros dois continuam Outro
        (await KindInQueueAsync(site, songs[0])).Should().Be(MediaKind.Karaoke);
        (await KindsAsync(site, songs)).Should().Equal(MediaKind.Karaoke, MediaKind.Other, MediaKind.Other);

        // E uma busca normal que o traz de novo não desfaz a marca
        await phone.SetKaraokeAsync(on: false);
        await phone.SearchYouTubeAsync("Boate Azul");
        youtube.Searches.Should().HaveCount(2);
        (await KindsAsync(site, songs)).Should().Equal(MediaKind.Karaoke, MediaKind.Other, MediaKind.Other);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task Quem_decide_o_tipo_e_a_busca_de_onde_saiu_o_pedido_e_nao_o_cookie()
    {
        // Dado uma busca de cada modo, com o modo trocado depois de cada uma
        using var youtube = new ScriptedYouTube().Finds("Evidências karaokê", First, Second).Finds("Evidências", Second, Third);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        await phone.SetKaraokeAsync(on: true);
        var karaoke = await phone.SearchYouTubeAsync("Evidências");
        await phone.SetKaraokeAsync(on: false);
        var plain = await phone.SearchYouTubeAsync("Evidências");
        plain.Should().NotBe(karaoke);

        // Quando pede da busca de karaokê com o modo desligado, então o pedido é Karaokê
        var fromKaraoke = (await phone.GetAsync(karaoke)).ShouldBeOk().ValuesOf("mediaId");
        fromKaraoke.Should().HaveCount(2);
        await RequestAsync(phone, fromKaraoke[0], KaraokePhone.SearchIn(karaoke));
        (await KindInQueueAsync(site, fromKaraoke[0])).Should().Be(MediaKind.Karaoke);

        // E, da busca normal com o modo ligado, não, nem no vídeo que as duas buscas trouxeram
        await phone.SetKaraokeAsync(on: true);
        var fromPlain = (await phone.GetAsync(plain)).ShouldBeOk().ValuesOf("mediaId");
        fromPlain[0].Should().Be(fromKaraoke[1]);
        await RequestAsync(phone, fromPlain[0], KaraokePhone.SearchIn(plain));
        (await KindInQueueAsync(site, fromPlain[0])).Should().Be(MediaKind.Other);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task A_comanda_que_manda_o_codigo_da_busca_de_outra_pede_sem_mudar_o_tipo()
    {
        // AB-02, pela tela: a comanda 7 com o código da busca da 12
        using var youtube = new ScriptedYouTube().Finds("Evidências karaokê", First, Second);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var owner = await site.EnterAsync(12);
        using var other = await site.EnterAsync(7);
        await owner.SetKaraokeAsync(on: true);
        await other.SetKaraokeAsync(on: true);
        var address = await owner.SearchYouTubeAsync("Evidências");
        var songs = (await owner.GetAsync(address)).ShouldBeOk().ValuesOf("mediaId");

        await RequestAsync(other, songs[1], KaraokePhone.SearchIn(address));
        (await KindInQueueAsync(site, songs[1])).Should().Be(MediaKind.Other);

        // E a dona da busca consegue
        await RequestAsync(owner, songs[0], KaraokePhone.SearchIn(address));
        (await KindInQueueAsync(site, songs[0])).Should().Be(MediaKind.Karaoke);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task A_marca_vem_antes_do_pedido_e_fica_tambem_quando_ele_e_recusado()
    {
        // Dado um vídeo que a comanda 7 achou numa busca normal e já pediu
        using var youtube = new ScriptedYouTube().Finds("Evidências", First).Finds("Evidências karaokê", First);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var other = await site.EnterAsync(7);
        using var phone = await site.EnterAsync(12);
        var plain = await other.SearchYouTubeAsync("Evidências");
        var song = (await other.GetAsync(plain)).ShouldBeOk().ValuesOf("mediaId").Should().ContainSingle().Subject;
        await RequestAsync(other, song, KaraokePhone.SearchIn(plain));
        (await KindsAsync(site, [song])).Should().Equal(MediaKind.Other);

        // Quando a 12 pede o mesmo de uma busca de karaokê, então a fila recusa, e o vídeo já é Karaokê
        await phone.SetKaraokeAsync(on: true);
        var karaoke = await phone.SearchYouTubeAsync("Evidências");
        var refused = await phone.SendAsync("/b/rock/pedidos", ("mediaId", song), ("busca", KaraokePhone.SearchIn(karaoke)));
        refused.ShouldRefuse(QueueErrors.RequestedByOther.Message);
        (await site.QueueAsync()).Next.Should().ContainSingle();
        (await KindsAsync(site, [song])).Should().Equal(MediaKind.Karaoke);
    }

    private static async Task RequestAsync(GuestPhone phone, string song, string search)
    {
        var sent = await phone.SendAsync("/b/rock/pedidos", ("mediaId", song), ("busca", search));
        sent.Status.Should().Be(HttpStatusCode.SeeOther, "o pedido é aceito. A página diz: {0}", sent.Text);
        sent.Location.Should().StartWith("/b/rock/fila?novo=");
    }

    private static async Task<MediaKind> KindInQueueAsync(GuestSite site, string song) =>
        (await site.QueueAsync()).Next.Should().ContainSingle(item => item.Media.MediaId == Guid.Parse(song)).Subject.Media.Kind;

    private static async Task<List<MediaKind>> KindsAsync(GuestSite site, IEnumerable<string> songs)
    {
        List<MediaKind> kinds = [];
        foreach (var song in songs)
        {
            kinds.Add((await site.Factory.FindSongAsync(site.Rock, Guid.Parse(song)))!.Kind);
        }

        return kinds;
    }
}
