using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O bar que desligou o karaokê, pelas telas do cliente e pela TV (SPEC-0055, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class WithoutKaraokeTests(PostgresFixture db)
{
    private const string Buscar = "/b/rock/buscar";
    private const string Orders = "/b/rock/pedidos";

    // O 2º da planilha é a versão karaokê de "Evidências".
    private const string KaraokeCode = "juker000002";

    private static readonly SheetSong[] Songs =
    [
        new("Evidências", "4:38"),
        new("Evidências", "4:41", Kind: "karaoke"),
        new("Tempo Perdido", House: true),
        new("Boemia", House: true, Kind: "karaoke"),
        new("Fio de Cabelo", Kind: "karaoke"),
    ];

    private static readonly FakeVideo Video = new("cantar00001", "Evidências para cantar");

    /// <summary>Os caminhos por que o cliente ainda alcança uma versão karaokê. Cada um devolve o envio, preparado com o karaokê ligado.</summary>
    private static readonly Dictionary<string, Func<GuestSite, GuestPhone, Task<Sending>>> Paths = new(StringComparer.Ordinal)
    {
        ["pelo código"] = async (site, _) => new(Orders, ("mediaId", await KaraokeIdAsync(site))),
        ["Pedir de novo"] = async (site, phone) =>
        {
            // O pedido da tela, que a pessoa tirou da fila depois
            (await phone.SendAsync(Orders, ("mediaId", await KaraokeIdAsync(site)))).Status.Should().Be(HttpStatusCode.SeeOther);
            await site.RemoveOwnAsync((await site.QueueAsync()).Next.Should().ContainSingle(item => item.Comanda == 12).Subject);
            var (action, fields) = (await phone.GetAsync("/b/rock/minhas")).ShouldBeOk().SendingOf("Pedir de novo");
            return new(action, fields);
        },
        ["pelo link"] = (_, _) => Task.FromResult(new Sending("/b/rock/link", ("link", LinkShortcuts.LinkTo(KaraokeCode)))),
        ["de uma busca de karaokê antiga"] = async (_, phone) =>
        {
            await phone.SetKaraokeAsync(on: true);
            var results = await phone.SearchYouTubeAsync("Evidências");
            var song = (await phone.GetAsync(results)).ShouldBeOk().ValuesOf("mediaId").Should().ContainSingle().Subject;
            return new(Orders, ("mediaId", song), ("busca", KaraokePhone.SearchIn(results)));
        },
    };

    public static TheoryData<string> PathNames => [.. Paths.Keys];

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-02")]
    public async Task Buscar_so_traz_clipe_com_o_cookie_ainda_no_celular_e_ligado_de_novo_tudo_volta()
    {
        // Dado a comanda 12 com o Modo karaokê ligado
        using var youtube = new ScriptedYouTube();
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);
        await phone.SetKaraokeAsync(on: true);
        (await phone.OpenSearchAsync(karaoke: true, "evidencias")).Songs.Should().ContainSingle().Which.Should().Contain("Karaokê");

        // Quando o bar desliga o karaokê
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: false);

        // Então a busca e o trecho dela só têm o clipe, e nada na tela fala em karaokê
        phone.Cookie(KaraokePhone.Cookie, Buscar).Should().NotBeNull();
        foreach (var address in new[] { Buscar, $"{Buscar}/trecho" })
        {
            var found = (await phone.GetAsync($"{address}?q=evidencias")).ShouldBeOk();
            found.Songs.Should().ContainSingle().Which.Should().Contain("Evidências");
            ShouldNotMentionKaraoke(found);

            var open = (await phone.GetAsync(address)).ShouldBeOk();
            open.Rows(GuestTexts.Suggestions).Should().ContainSingle().Which.Should().Contain("Tempo Perdido");
            ShouldNotMentionKaraoke(open);
        }

        // E a busca no YouTube é a comum, também na página de resultados
        var results = (await phone.GetAsync(await phone.SearchYouTubeAsync("Evidências"))).ShouldBeOk();
        youtube.Searches.Should().ContainSingle().Which["q"].Should().Be("Evidências");
        ShouldNotMentionKaraoke(results);

        // Quando o bar liga de novo, então a próxima tela já tem tudo, com o modo como estava
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: true);
        (await phone.OpenSearchAsync(karaoke: true, "evidencias")).Songs.Should().ContainSingle().Which.Should().Contain("Karaokê");
        (await phone.OpenSearchAsync(karaoke: true)).Rows(GuestTexts.Suggestions).Should().ContainSingle().Which.Should().Contain("Boemia");
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-02")]
    public async Task Ligar_o_modo_a_mao_nao_grava_o_cookie_nem_deixa_pedir_a_versao_karaoke()
    {
        // AB-01: a tela não tem mais o botão, mas o endereço existe, e a comanda 12 sabe o código da versão karaokê
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        var karaoke = await KaraokeIdAsync(site);
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: false);

        // Quando ela liga o modo, então volta para Buscar sem cookie nenhum
        var sent = await phone.SendAsync("/b/rock/karaoke", ("ligado", 1), ("q", "evidencias"));
        sent.ShouldGoTo($"{Buscar}?q=evidencias").Cookies.Should().BeEmpty();
        phone.Cookie(KaraokePhone.Cookie, Buscar).Should().BeNull();

        // E, das duas versões, só o clipe entra na fila
        var clip = (await site.SongAsync("Evidências")).MediaId;
        (await phone.SendAsync(Orders, ("mediaId", karaoke))).ShouldRefuse(QueueErrors.MediaUnavailable.Message);
        (await phone.SendAsync(Orders, ("mediaId", clip))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.QueueAsync()).Next.Should().ContainSingle().Which.Media.MediaId.Should().Be(clip);

        // E o modo não estava guardado para quando o karaokê volta
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: true);
        (await phone.OpenSearchAsync(karaoke: false, "evidencias")).Songs.Should().HaveCount(2);
    }

    [Theory]
    [MemberData(nameof(PathNames))]
    [Trait("Spec", "SPEC-0055:IT-02")]
    public async Task A_versao_karaoke_e_recusada_por_qualquer_caminho_e_o_clipe_entra(string path)
    {
        // Dado um envio que a comanda 12 preparou com o karaokê ligado
        using var youtube = new ScriptedYouTube().Finds("Evidências karaokê", Video);
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);
        var sending = await Paths[path](site, phone);
        (await site.QueueAsync()).Next.Should().BeEmpty();

        // Quando o bar desliga o karaokê e ela envia, então é recusada, e nada entra na fila
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: false);
        (await phone.SendAsync(sending.Address, sending.Fields)).ShouldRefuse(QueueErrors.MediaUnavailable.Message);
        (await site.QueueAsync()).Next.Should().BeEmpty();

        // E o clipe entra
        var clip = await site.SongAsync("Evidências");
        clip.Kind.Should().Be(MediaKind.Clip);
        (await phone.SendAsync(Orders, ("mediaId", clip.MediaId))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.QueueAsync()).Next.Should().ContainSingle().Which.Media.MediaId.Should().Be(clip.MediaId);

        // E, com o karaokê de volta, o mesmo envio vale
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: true);
        (await phone.SendAsync(sending.Address, sending.Fields)).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.QueueAsync()).Next.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-02")]
    public async Task O_karaoke_que_ja_esperava_continua_na_fila_e_toca()
    {
        // Dado um karaokê que a comanda 7 já pediu
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(7);
        var waiting = await site.RequestAsync(7, "Fio de Cabelo", phone.Device);
        var queue = await site.ReadQueueAsync();

        // Quando o bar desliga o karaokê, então ninguém mais o acha, mas a fila é a mesma
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: false);
        (await site.Factory.SearchAsync(site.Rock, "fio de cabelo")).Should().BeEmpty();
        (await site.ReadQueueAsync()).Should().Equal(queue);
        (await phone.GetAsync("/b/rock/fila")).ShouldBeOk().Rows(GuestTexts.Next).Should().ContainSingle().Which.Should().Contain("Fio de Cabelo");

        // E a TV o toca como karaokê
        using var tv = await site.ConnectTvAsync();
        var now = (await tv.IdleAsync()).Now;
        now.Should().NotBeNull();
        (now.RequestId, now.Title, now.Kind, now.Comanda).Should().Be((waiting.RequestId, "Fio de Cabelo", "karaoke", 7));
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-03")]
    public async Task A_TV_toca_a_playlist_da_casa_inteira_enquanto_as_sugestoes_escondem_o_karaoke()
    {
        // Dado a playlist da casa com um clipe e um karaokê, num bar sem karaokê e com a fila vazia
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: false);
        (await phone.GetAsync(Buscar)).ShouldBeOk().Rows(GuestTexts.Suggestions).Should().ContainSingle().Which.Should().Contain("Tempo Perdido");

        // Quando a primeira da casa acaba, então a TV toca a outra, que é karaokê
        using var tv = await site.ConnectTvAsync();
        var first = (await tv.IdleAsync()).Now;
        first.Should().NotBeNull();
        first.Title.Should().Be("Tempo Perdido");
        site.Factory.Time.Advance(TimeSpan.FromMinutes(3));
        var second = (await tv.EndAsync(first.RequestId)).Now;
        second.Should().NotBeNull();
        (second.Title, second.Kind).Should().Be(("Boemia", "karaoke"));
    }

    private static void ShouldNotMentionKaraoke(GuestPage page) =>
        page.Text.Should().NotContainEquivalentOf("karaokê").And.NotContain(KaraokePhone.Sing);

    private static async Task<Guid> KaraokeIdAsync(GuestSite site) =>
        (await site.Factory.SearchAsync(site.Rock, "evidencias", karaokeOnly: true)).Should().ContainSingle().Subject.MediaId;

    private async Task<GuestSite> OpenAsync(ScriptedYouTube? youtube = null)
    {
        var site = await GuestSite.OpenAsync(db, factory =>
        {
            if (youtube is not null)
            {
                factory.UseYouTube(youtube);
            }
        });
        await site.ImportAsync(Songs);
        return site;
    }

    private sealed record Sending(string Address, params (string Name, object Value)[] Fields);
}
