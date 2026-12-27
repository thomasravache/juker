using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>A busca no YouTube pelas telas do cliente (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalSearchTests(PostgresFixture db)
{
    private const string Search = "Não achou? Procurar no YouTube";
    private const string Script = "<script>alert(1)</script>";

    private static readonly FakeVideo Hostile = new("titulomal01", Script) { Channel = "Canal & Cia" };
    private static readonly FakeVideo Studio = new("estudio0002", "Boate Azul de Fora");

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-06")]
    public async Task Buscar_leva_a_pagina_de_resultados_que_recarrega_sem_gastar_e_mostra_titulo_como_texto()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Hostile, Studio);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);

        // Dado Buscar com texto, que mostra o botão e as 5 buscas; sem texto, nada
        var empty = (await phone.GetAsync("/b/rock/buscar?q=Boate%20Azul")).ShouldBeOk();
        empty.Buttons.Should().Contain(Search);
        empty.Text.Should().Contain("Restam 5 de 5 buscas nesta noite.");
        (await phone.GetAsync("/b/rock/buscar")).ShouldBeOk().Buttons.Should().NotContain(Search);

        // Quando envia o texto e abre duas vezes o endereço que recebeu
        var address = await SearchAsync(phone, "Boate Azul");
        var pages = new[] { await phone.GetAsync(address), await phone.GetAsync(address) };

        // Então saiu uma chamada só, e as duas páginas são iguais
        youtube.Searches.Should().ContainSingle();
        foreach (var page in pages)
        {
            page.ShouldBeOk();
            page.Text.Should().Contain("“Boate Azul” no YouTube")
                .And.Contain("Restam 4 de 5 buscas nesta noite.")
                .And.Contain("Vídeos do YouTube");
            page.Songs.Should().HaveCount(2).And.OnlyContain(song => song.EndsWith("Pedir", StringComparison.Ordinal));
            page.Songs[0].Should().Contain(Script).And.Contain("Canal & Cia");
            page.Songs[1].Should().Contain("Boate Azul de Fora");
            page.Html.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;").And.NotContain(Script);
            Uri.UnescapeDataString(page.LinkTo("Voltar para a busca")!).Should().Be("/b/rock/buscar?q=Boate Azul");
        }

        // E o que veio de fora não aparece em Buscar, que já conta a busca gasta
        var after = (await phone.GetAsync("/b/rock/buscar?q=Boate%20Azul")).ShouldBeOk();
        after.Songs.Should().BeEmpty();
        after.Text.Should().Contain("Restam 4 de 5 buscas nesta noite.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-06")]
    public async Task Outra_comanda_nesse_endereco_volta_para_Buscar_sem_ver_nada()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var owner = await site.EnterAsync(12);
        using var friend = await site.EnterAsync(12);
        using var other = await site.EnterAsync(7);
        var address = await SearchAsync(owner, "Boate Azul");

        // A comanda 7 recebe só o caminho de Buscar, sem o texto nem os vídeos
        (await other.GetAsync(address)).ShouldGoTo("/b/rock/buscar");

        // E a 12 vê, em qualquer aparelho dela
        foreach (var phone in new[] { owner, friend })
        {
            (await phone.GetAsync(address)).ShouldBeOk().Songs.Should().ContainSingle().Which.Should().Contain("Boate Azul de Fora");
        }

        // Endereço de busca que nunca existiu dá no mesmo
        (await owner.GetAsync($"/b/rock/youtube/{Guid.NewGuid()}")).ShouldGoTo("/b/rock/buscar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-06")]
    public async Task Pedido_recusado_na_pagina_de_resultados_a_mostra_de_novo_com_o_erro()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Hostile, Studio);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        using var other = await site.EnterAsync(20);
        var address = await SearchAsync(phone, "Boate Azul");
        var search = address[(address.LastIndexOf('/') + 1)..];

        // Dado que cada "Pedir" da página leva a busca dela, e que a comanda 20 pediu a segunda música
        var results = (await phone.GetAsync(address)).ShouldBeOk();
        results.ValuesOf("busca").Should().Equal(search, search);
        var songs = results.ValuesOf("mediaId");
        songs.Should().HaveCount(2);
        var requested = await other.SendAsync("/b/rock/pedidos", ("mediaId", songs[1]));
        requested.Status.Should().Be(HttpStatusCode.SeeOther, "uma música de fora pode ser pedida. A página diz: {0}", requested.Text);

        // Quando a comanda 12 pede a mesma dali, então a página volta com o erro
        var refused = await phone.SendAsync("/b/rock/pedidos", ("mediaId", songs[1]), ("busca", search));
        refused.ShouldRefuse(QueueErrors.RequestedByOther.Message);
        refused.Text.Should().Contain("“Boate Azul” no YouTube").And.Contain("Restam 4 de 5 buscas nesta noite.");
        refused.Songs.Should().HaveCount(2);

        // E busca que não é dela é ignorada: volta Buscar, com o mesmo erro
        foreach (var unknown in new[] { $"{Guid.NewGuid()}", "abc" })
        {
            var plain = await phone.SendAsync("/b/rock/pedidos", ("mediaId", songs[1]), ("busca", unknown));
            plain.ShouldRefuse(QueueErrors.RequestedByOther.Message);
            plain.Text.Should().NotContain("no YouTube");
        }

        // E a primeira, que ninguém pediu, entra na fila
        (await phone.SendAsync("/b/rock/pedidos", ("mediaId", songs[0]), ("busca", search))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.WaitingAsync()).Should().Equal(Script, "Boate Azul de Fora");
        youtube.Searches.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-06")]
    public async Task Sexta_busca_da_noite_responde_429_e_texto_curto_volta_a_Buscar_sem_gastar()
    {
        using var youtube = new ScriptedYouTube().Finds("nada disso");
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);

        // "a" não gasta
        (await phone.SendAsync("/b/rock/youtube", ("q", "a"))).ShouldGoTo("/b/rock/buscar?q=a");

        // Dado 5 buscas, a primeira sem achar nada
        var nothing = (await phone.GetAsync(await SearchAsync(phone, "nada disso"))).ShouldBeOk();
        nothing.Songs.Should().BeEmpty();
        nothing.Text.Should().Contain("Não achamos “nada disso” no YouTube. Tente só o nome da música ou do artista.")
            .And.Contain("Restam 4 de 5 buscas nesta noite.");
        foreach (var number in new[] { 2, 3, 4 })
        {
            await SearchAsync(phone, $"música {number}");
        }

        (await phone.GetAsync("/b/rock/buscar?q=outra")).Text.Should().Contain("Resta 1 de 5 buscas nesta noite.");
        var last = await SearchAsync(phone, "música 5");

        // Quando vem a 6ª, então volta Buscar com o mesmo texto e o erro no alto
        var refused = await phone.SendAsync("/b/rock/youtube", ("q", "a sexta"));
        refused.Status.Should().Be(HttpStatusCode.TooManyRequests);
        refused.Alerts.Should().Equal("Sua comanda já usou as 5 buscas desta noite. Procure no catálogo do bar.");
        refused.Text.Should().Contain("Não achamos “a sexta” no catálogo do bar.");
        youtube.Searches.Should().HaveCount(5);

        // E o botão continua, porque texto guardado ainda responde
        refused.Buttons.Should().Contain(Search);
        (await SearchAsync(phone, "Música 5")).Should().Be(last);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-06")]
    public async Task Comanda_bloqueada_nao_ve_o_botao_e_a_busca_dela_nao_sai()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        await site.BlockAsync(12);

        var page = (await phone.GetAsync("/b/rock/buscar?q=Boate%20Azul")).ShouldBeOk();
        page.Buttons.Should().NotContain(Search);
        page.Text.Should().NotContain("buscas nesta noite");

        (await phone.SendAsync("/b/rock/youtube", ("q", "Boate Azul"))).ShouldRefuse(QueueErrors.ComandaBlocked.Message);
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-06")]
    public async Task YouTube_fora_do_ar_volta_a_Buscar_com_o_catalogo_funcionando()
    {
        using var youtube = new ScriptedYouTube().FailsSearch(HttpStatusCode.BadRequest);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        await site.AddSongsAsync(["Boate Azul"]);
        using var phone = await site.EnterAsync(12);

        var refused = await phone.SendAsync("/b/rock/youtube", ("q", "boate azul"));

        refused.ShouldRefuse(ExternalShortcuts.Unavailable.Message);
        refused.Songs.Should().ContainSingle().Which.Should().Contain("Pedir");
        refused.Text.Should().Contain("Restam 5 de 5 buscas nesta noite.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-06")]
    public async Task Privacidade_diz_o_que_vai_para_o_Google_e_quando_o_registro_some()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        var page = (await phone.GetAsync("/privacidade")).ShouldBeOk();

        page.Section("YouTube").Should().NotBeNull().And.EndWith(
            "O texto que você procura no YouTube vai para o Google sem o número da comanda e sem o código do aparelho. "
            + "O Juker apaga o registro de quem procurou até um dia depois da noite; nas cópias de segurança, ele some em até 30 dias.");
    }

    // Envia a busca, que tem de dar certo, e devolve o endereço da página de resultados.
    private static async Task<string> SearchAsync(GuestPhone phone, string text)
    {
        var sent = await phone.SendAsync("/b/rock/youtube", ("q", text));
        sent.Status.Should().Be(HttpStatusCode.SeeOther, "a busca por {0} dá certo. A página diz: {1}", text, sent.Text);
        sent.Location.Should().MatchRegex("^/b/rock/youtube/[0-9a-f-]{36}$").And.NotEndWith($"{Guid.Empty}");
        return sent.Location!;
    }
}
