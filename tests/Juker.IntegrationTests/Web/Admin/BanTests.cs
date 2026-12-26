using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>"Não tocar mais aqui" e "Desfazer".</summary>
[Trait("Category", "Integration")]
public sealed class BanTests(PostgresFixture db)
{
    private const string Ban = "/admin/vetar";
    private const string Undo = "/admin/vetar/desfazer";
    private const string NotFound = "Não achamos essa música.";

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-06")]
    public async Task Vetar_tira_da_fila_ou_pula_e_Desfazer_devolve_a_musica_mas_nao_o_pedido()
    {
        // Dado a comanda 12 tocando com a TV ligada e a 7 e a 30 esperando
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var waiting = await site.RequestAsync(7, "Boate Azul");
        await site.RequestAsync(30, "Tempo Perdido");
        using var ana = await site.EnterAsync();

        // Quando ela veta a que espera, então a música sai da fila e da busca, e a que toca continua
        (await ana.SendAsync(Ban, ("mediaId", waiting.Media.MediaId), ("requestId", waiting.RequestId)))
            .ShouldGoTo($"/admin?vetada={waiting.Media.MediaId}");
        await site.ShouldPlayAsync("Evidências", "Tempo Perdido");
        (await site.PlayableAsync()).Should().BeEquivalentTo("Evidências", "Tempo Perdido");
        await ShouldOfferUndoAsync(waiting.Media.MediaId, "Boate Azul");

        // Quando ela veta a que toca, então a próxima começa na hora
        (await ana.SendAsync(Ban, ("mediaId", playing.Media.MediaId), ("requestId", playing.RequestId)))
            .ShouldGoTo($"/admin?vetada={playing.Media.MediaId}");
        await site.ShouldPlayAsync("Tempo Perdido");
        (await site.PlayableAsync()).Should().BeEquivalentTo("Tempo Perdido");
        await ShouldOfferUndoAsync(playing.Media.MediaId, "Evidências");

        // Quando ela desfaz a da 7, então a música volta a ser achada, o pedido não volta e o aviso some
        (await ana.SendAsync(Undo, ("mediaId", waiting.Media.MediaId))).ShouldGoTo("/admin");
        (await site.PlayableAsync()).Should().BeEquivalentTo("Boate Azul", "Tempo Perdido");
        await site.ShouldPlayAsync("Tempo Perdido");
        await ShouldNotOfferUndoAsync($"{waiting.Media.MediaId}");

        async Task ShouldOfferUndoAsync(Guid mediaId, string title)
        {
            var page = (await ana.GetAsync($"/admin?vetada={mediaId}")).ShouldBeOk();
            page.Text.Should().Contain($"“{title}” não toca mais aqui.").And.Contain("Desfazer");
            page.ValueOf("mediaId").Should().Be($"{mediaId}", "o Desfazer vem antes do trecho e leva a música do aviso");
            page.Alerts().Should().BeEmpty();
        }

        async Task ShouldNotOfferUndoAsync(string banned)
        {
            var page = (await ana.GetAsync($"/admin?vetada={banned}")).ShouldBeOk();
            page.Text.Should().NotContainAny("não toca mais aqui", "Desfazer");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-06")]
    public async Task Vetar_com_a_tela_atrasada_veta_a_musica_e_nao_atinge_a_que_toca_agora()
    {
        // Dado que a música que estava na tela já deu lugar à outra
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido"]);
        var late = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        await site.RequestAsync(7, "Boate Azul");
        await site.RequestAsync(30, "Tempo Perdido");
        using var ana = await site.EnterAsync();
        (await ana.SendAsync("/admin/pular", ("requestId", late.RequestId))).ShouldGoTo("/admin");
        await site.ShouldPlayAsync("Boate Azul", "Tempo Perdido");

        // Quando ela veta a antiga, então a recusa da fila não vira erro e a nova segue
        (await ana.SendAsync(Ban, ("mediaId", late.Media.MediaId), ("requestId", late.RequestId)))
            .ShouldGoTo($"/admin?vetada={late.Media.MediaId}");

        await site.ShouldPlayAsync("Boate Azul", "Tempo Perdido");
        (await site.PlayableAsync()).Should().BeEquivalentTo("Boate Azul", "Tempo Perdido");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-06")]
    public async Task Musica_que_nao_existe_e_recusada_e_o_aviso_de_uma_que_toca_nao_aparece()
    {
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        using var ana = await site.EnterAsync();

        // O pedido vale, mas a música não: nada muda
        foreach (var unknown in new[] { $"{Guid.NewGuid()}", "abc", "" })
        {
            (await ana.SendAsync(Ban, ("mediaId", unknown), ("requestId", playing.RequestId))).ShouldRefuse(NotFound);
            (await ana.SendAsync(Undo, ("mediaId", unknown))).ShouldRefuse(NotFound);
        }

        (await ana.SendAsync(Ban)).ShouldRefuse(NotFound);
        await site.ShouldPlayAsync("Evidências");
        (await site.PlayableAsync()).Should().HaveCount(2);

        // E um endereço escrito à mão não inventa aviso
        foreach (var address in new[] { $"{playing.Media.MediaId}", $"{Guid.NewGuid()}", "abc", "" })
        {
            var page = (await ana.GetAsync($"/admin?vetada={address}")).ShouldBeOk();
            page.Text.Should().NotContainAny("não toca mais aqui", "Desfazer");
            page.Alerts().Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-06")]
    public async Task Vetar_com_o_pedido_malformado_nao_muda_nada_nem_a_musica()
    {
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var waiting = await site.RequestAsync(7, "Boate Azul");
        using var ana = await site.EnterAsync();
        var before = await site.ReadStateAsync(site.Rock);

        foreach (var song in new[] { playing.Media.MediaId, waiting.Media.MediaId })
        {
            (await ana.SendAsync(Ban, ("mediaId", song), ("requestId", "abc"))).ShouldGoTo("/admin");
            (await ana.SendAsync(Ban, ("mediaId", song), ("requestId", ""))).ShouldGoTo("/admin");
            (await ana.SendAsync(Ban, ("mediaId", song))).ShouldGoTo("/admin");
        }

        (await site.ReadStateAsync(site.Rock)).Should().Equal(before);
    }
}
