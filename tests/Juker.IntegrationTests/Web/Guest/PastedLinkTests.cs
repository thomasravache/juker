using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Colar o link do YouTube pelas telas do cliente (SPEC-0046, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class PastedLinkTests(PostgresFixture db)
{
    private const string Label = "Colar link do YouTube";
    private const string Send = "Pedir pelo link";
    private const string Address = "/b/rock/link";
    private const string Link = "https://youtu.be/abcDEF123_-";

    private static readonly FakeVideo Studio = new("abcDEF123_-", "Boate Azul de Fora");

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Link_colado_em_Buscar_vira_pedido_e_leva_para_a_fila()
    {
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);

        // Dado Buscar com e sem texto pesquisado, com o campo vazio e sem erro
        foreach (var address in new[] { "/b/rock/buscar", "/b/rock/buscar?q=Boate%20Azul" })
        {
            var search = (await phone.GetAsync(address)).ShouldBeOk();
            search.Text.Should().Contain(Label);
            search.ValuesOf("link").Should().Equal("");
            search.DescriptionOf("link").Should().BeNull();
            search.SendingOf(Send).Action.Should().Be(Address);
        }

        // Quando a comanda 12 envia o link
        var sent = await phone.SendAsync(Address, ("link", Link));

        // Então ela cai na fila com o pedido dela, que é o vídeo do link
        sent.Status.Should().Be(HttpStatusCode.SeeOther, "a página diz: {0}", sent.Text);
        var request = (await site.QueueAsync()).Next.Should().ContainSingle().Subject;
        sent.Location.Should().Be($"/b/rock/fila?novo={request.RequestId}");
        (request.Comanda, request.DeviceId, request.Media.ExternalId, request.Media.Title, request.Media.Kind)
            .Should().Be((12, phone.Device, Studio.Id, Studio.Title, MediaKind.Other));
        (await phone.GetAsync(sent.Location!)).ShouldBeOk().Text.Should().Contain("Pedido feito! É a 1ª da fila.");
        youtube.Operations.Should().Equal("videos");
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Com_o_modo_karaoke_ligado_o_video_do_link_continua_do_tipo_Outro()
    {
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        await phone.SetKaraokeAsync(on: true);
        (await phone.OpenSearchAsync(karaoke: true)).Buttons.Should().Contain(Send);

        (await phone.SendAsync(Address, ("link", Link))).Status.Should().Be(HttpStatusCode.SeeOther);

        (await site.QueueAsync()).Next.Should().ContainSingle().Which.Media.Kind.Should().Be(MediaKind.Other);
    }

    [Theory]
    [InlineData("https://vimeo.com/1")]
    [InlineData("\"><script>alert(1)</script>")]
    [InlineData("")]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Link_que_nao_vale_volta_no_campo_com_o_erro_ligado_a_ele(string link)
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);

        var refused = await phone.SendAsync(Address, ("link", link));

        // O erro é do campo, e não do alto da página
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.DescriptionOf("link").Should().Be(LinkShortcuts.Invalid.Message);
        refused.Alerts.Should().BeEmpty();
        refused.Text.Split(LinkShortcuts.Invalid.Message).Should().HaveCount(2, "o erro aparece uma vez só");

        // E o link volta como texto, na tela Buscar inteira
        refused.ValuesOf("link").Should().Equal(link);
        refused.Html.Should().NotContain("<script>alert(1)").And.Contain("</html>");
        refused.Buttons.Should().Contain("Buscar").And.Contain(Send);
        (await site.QueueAsync()).Next.Should().BeEmpty();
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Envio_sem_o_campo_e_link_invalido()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);

        var refused = await phone.SendAsync(Address, ("outro", 1));

        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.DescriptionOf("link").Should().Be(LinkShortcuts.Invalid.Message);
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Recusa_do_pedido_ou_do_YouTube_aparece_no_alto_com_o_link_ainda_no_campo()
    {
        // Dado a música que a comanda 7 já pediu, também por link
        using var youtube = new ScriptedYouTube().Knows(Studio, new FakeVideo("dozeminuto1", "Doze") { Duration = "PT12M" });
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var other = await site.EnterAsync(7);
        using var phone = await site.EnterAsync(12);
        (await other.SendAsync(Address, ("link", Link))).Status.Should().Be(HttpStatusCode.SeeOther);

        // Quando a 12 cola o mesmo, então é a fila que recusa
        await ShouldRefuseAsync(phone, Link, QueueErrors.RequestedByOther.Message);

        // E a que não existe, a comprida e a que o YouTube não respondeu são recusadas antes do pedido
        await ShouldRefuseAsync(phone, "https://youtu.be/naoexiste01", QueueErrors.MediaUnavailable.Message);
        await ShouldRefuseAsync(phone, "https://youtu.be/dozeminuto1", QueueErrors.MediaTooLong.Message);
        youtube.FailsVideos(HttpStatusCode.BadRequest);
        await ShouldRefuseAsync(phone, "https://youtu.be/semresposta", LinkShortcuts.Unavailable.Message);

        (await site.WaitingAsync()).Should().Equal(Studio.Title);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Decimo_primeiro_link_responde_429_mesmo_depois_de_sair_e_entrar_de_novo()
    {
        // Dado a comanda 12, que já colou 10 links
        var videos = LinkShortcuts.Videos("natela0", 11);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        await site.Factory.PasteAllAsync(site.Rock, 12, videos[..10]);
        var eleventh = LinkShortcuts.LinkTo(videos[10].Id);

        await ShouldHaveNoLinksAsync(phone);

        // Quando sai e entra de novo, entra por outro celular ou a equipe recomeça a fila, então nada volta
        (await phone.SendAsync("/b/rock/sair")).ShouldGoTo("/b/rock");
        await site.EnterAsync(phone, 12);
        await ShouldHaveNoLinksAsync(phone);
        using var friend = await site.EnterAsync(12);
        await ShouldHaveNoLinksAsync(friend);
        await site.ResetEntriesAsync();
        await site.EnterAsync(phone, 12);
        await ShouldHaveNoLinksAsync(phone);

        // E o vídeo que o Juker já conhece ainda entra na fila
        (await phone.SendAsync(Address, ("link", LinkShortcuts.LinkTo(videos[0].Id)))).Status.Should().Be(HttpStatusCode.SeeOther);

        async Task ShouldHaveNoLinksAsync(GuestPhone from)
        {
            var refused = await from.SendAsync(Address, ("link", eleventh));
            refused.Status.Should().Be(HttpStatusCode.TooManyRequests);
            refused.Alerts.Should().Equal("Sua comanda já usou os 10 links desta noite.");
            refused.ValuesOf("link").Should().Equal(eleventh);
            refused.DescriptionOf("link").Should().BeNull();
            youtube.VideoLists.Should().HaveCount(10);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Comanda_bloqueada_ou_bar_desligado_nao_tem_o_campo_e_o_envio_e_recusado_sem_chamada()
    {
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        using var other = await site.EnterAsync(7);

        // Bloqueada, só a 12 perde o campo; o link inválido também recebe o texto do bloqueio
        await site.BlockAsync(12);
        await ShouldBeClosedAsync(phone, QueueErrors.ComandaBlocked.Message);
        (await other.GetAsync("/b/rock/buscar")).ShouldBeOk().Buttons.Should().Contain(Send);
        await site.UnblockAsync(12);

        // Desligado, todas perdem
        await site.Factory.SetExternalEnabledAsync(site.Rock, enabled: false);
        await ShouldBeClosedAsync(phone, ExternalShortcuts.Off.Message);
        await ShouldBeClosedAsync(other, ExternalShortcuts.Off.Message);
        youtube.Operations.Should().BeEmpty();

        // E, ligado de novo, o mesmo link entra
        await site.Factory.SetExternalEnabledAsync(site.Rock, enabled: true);
        (await phone.SendAsync(Address, ("link", Link))).Status.Should().Be(HttpStatusCode.SeeOther);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Sem_a_chave_nao_ha_campo_e_o_envio_e_recusado()
    {
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseSetting("YouTube:ApiKey", ""));
        using var phone = await site.EnterAsync(12);

        await ShouldBeClosedAsync(phone, ExternalShortcuts.Off.Message);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Sem_sessao_o_envio_leva_a_entrar_sem_nenhuma_chamada()
    {
        // AB-01
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var visitor = site.Phone();

        (await visitor.SendAsync(Address, ("link", Link))).ShouldGoTo("/b/rock");
        youtube.Operations.Should().BeEmpty();
        (await site.QueueAsync()).Next.Should().BeEmpty();

        // E, depois de entrar, o mesmo envio vira pedido
        await site.EnterAsync(visitor, 12);
        (await visitor.SendAsync(Address, ("link", Link))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.WaitingAsync()).Should().Equal(Studio.Title);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-03")]
    public async Task Privacidade_diz_no_fim_que_o_link_tambem_vai_para_o_Google()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        (await phone.GetAsync("/privacidade")).ShouldBeOk().Section("YouTube").Should().EndWith(
            "nas cópias de segurança, ele some em até 30 dias. "
            + "O link que você cola também vai para o Google, do mesmo jeito, e some junto.");
    }

    // 422 com o texto no alto, e o link no campo, que não leva a culpa.
    private static async Task ShouldRefuseAsync(GuestPhone phone, string link, string message)
    {
        var refused = await phone.SendAsync(Address, ("link", link));
        refused.ShouldRefuse(message);
        refused.ValuesOf("link").Should().Equal(link);
        refused.DescriptionOf("link").Should().BeNull();
    }

    private static async Task ShouldBeClosedAsync(GuestPhone phone, string message)
    {
        List<GuestPage> pages = [];
        foreach (var address in new[] { "/b/rock/buscar", "/b/rock/buscar?q=Boate%20Azul" })
        {
            pages.Add((await phone.GetAsync(address)).ShouldBeOk());
        }

        foreach (var link in new[] { Link, "https://vimeo.com/1" })
        {
            pages.Add((await phone.SendAsync(Address, ("link", link))).ShouldRefuse(message));
        }

        foreach (var page in pages)
        {
            page.Text.Should().NotContain(Label);
            page.Buttons.Should().NotContain(Send);
            page.ValuesOf("link").Should().BeEmpty();
        }
    }
}
