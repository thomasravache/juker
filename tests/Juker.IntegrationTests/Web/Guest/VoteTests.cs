using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Admin;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O voto pela tela Fila, e o que cada um vê dele (SPEC-0019, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VoteTests(PostgresFixture db)
{
    private const string Song = "Boate Azul";

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-09")]
    public async Task O_voto_vale_pela_comanda_da_sessao_e_so_a_equipe_ve_de_quem_foi()
    {
        // Dado a 12 e a 3 dentro do bar, e um pedido da 7
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Song]);
        using var twelve = await site.EnterAsync(12);
        using var three = await site.EnterAsync(3);
        var request = await site.RequestAsync(7, Song);
        using var ana = await EnterAsStaffAsync(site);

        // Quando a 12 vota contra e diz ser a 9
        (await twelve.SendAsync(VoteOn(request), ("valor", -1), ("comanda", 9))).ShouldGoTo($"/b/rock/fila#pedido-{request.RequestId}");

        // Então a Fila dela mostra o saldo e o botão apertado
        await ShouldSeeAsync(twelve, "−1", like: "false", dislike: "true");

        // E a 3 vê só o saldo
        await ShouldSeeAsync(three, "−1", like: "false", dislike: "false");
        foreach (var address in new[] { "/b/rock/fila", "/b/rock/fila/trecho" })
        {
            var page = await three.GetAsync(address);
            page.Text.Should().NotContain("Contra").And.NotMatchRegex(@"\b(12|9)\b", "nada diz quem votou");
            page.Html.Should().NotContainAny("Contra", "comanda 12", "Comanda 12");
        }

        // E a equipe vê quem foi, na página e no trecho
        foreach (var address in new[] { "/admin", "/admin/trecho" })
        {
            (await ana.GetAsync(address)).ShouldBeOk().Rows.Should().ContainSingle()
                .Which.Should().Contain("Votos: −1").And.MatchRegex(@"Contra: comanda 12\b");
        }

        // Quando ela tira o voto, então não sobra nada dele
        (await twelve.SendAsync(VoteOn(request), ("valor", 0))).ShouldGoTo($"/b/rock/fila#pedido-{request.RequestId}");
        await ShouldSeeAsync(twelve, "0", like: "false", dislike: "false");
        (await ana.GetAsync("/admin")).ShouldBeOk().Rows.Should().ContainSingle().Which.Should().NotContainAny("Votos", "Contra");

        async Task ShouldSeeAsync(GuestPhone phone, string score, string like, string dislike)
        {
            foreach (var address in new[] { "/b/rock/fila", "/b/rock/fila/trecho" })
            {
                var page = (await phone.GetAsync(address)).ShouldBeOk();
                page.ScoreOf(Song).Should().Be(($"pedido-{request.RequestId}", score));
                page.VotesOn(Song).Should().Equal(($"Curtir “{Song}”", like), ($"Não curtir “{Song}”", dislike));
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-09")]
    public async Task O_voto_recusado_volta_a_Fila_com_o_motivo_e_nao_conta()
    {
        // Dado um pedido da 7 e um da 12, que está dentro do bar
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Song, "Evidências"]);
        using var phone = await site.EnterAsync(12);
        var request = await site.RequestAsync(7, Song);
        var own = await site.RequestAsync(12, "Evidências");

        // Então o que não é 1, 0 nem -1 é inválido
        foreach (var value in new[] { "-100", "2", "abc", "", "0.5", "99999999999" })
        {
            ShouldBeQueue((await phone.SendAsync(VoteOn(request), ("valor", value))).ShouldRefuse("Voto inválido."));
        }

        ShouldBeQueue((await phone.SendAsync(VoteOn(request))).ShouldRefuse("Voto inválido."));

        // E a própria música e a que não existe têm o texto de cada recusa
        ShouldBeQueue((await phone.SendAsync(VoteOn(own), ("valor", 1))).ShouldRefuse(QueueErrors.VoteOwn.Message));
        (await phone.SendAsync($"/b/rock/pedidos/{Guid.NewGuid()}/voto", ("valor", 1))).ShouldRefuse(QueueErrors.RequestNotFound.Message);

        // E a comanda bloqueada lê o motivo na faixa da Fila
        await site.BlockAsync(12);
        var blocked = await phone.SendAsync(VoteOn(request), ("valor", -1));
        blocked.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        blocked.Alerts.Should().BeEmpty();
        blocked.Text.Should().Contain(QueueErrors.ComandaBlocked.Message);
        ShouldBeQueue(blocked);
        await ShouldHaveScoreAsync(site, 0);

        // E, desbloqueada, o mesmo envio vale
        await site.UnblockAsync(12);
        (await phone.SendAsync(VoteOn(request), ("valor", -1))).ShouldGoTo($"/b/rock/fila#pedido-{request.RequestId}");
        await ShouldHaveScoreAsync(site, -1);

        static void ShouldBeQueue(GuestPage page) => page.Rows(GuestTexts.Next).Should().Contain(row => row.Contains(Song, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-09")]
    public async Task O_formulario_com_dois_valores_e_recusado_e_o_voto_de_antes_fica()
    {
        // Dado a 12 com uma curtida no pedido da 7
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Song]);
        using var phone = await site.EnterAsync(12);
        var request = await site.RequestAsync(7, Song);
        (await phone.SendAsync(VoteOn(request), ("valor", 1))).ShouldGoTo($"/b/rock/fila#pedido-{request.RequestId}");

        // Quando ela manda os dois valores, em qualquer ordem, então nenhum vale
        foreach (var (first, last) in new[] { (1, -1), (-1, 1), (0, -1) })
        {
            var page = (await phone.SendAsync(VoteOn(request), ("valor", first), ("valor", last))).ShouldRefuse("Voto inválido.");
            page.ScoreOf(Song).Should().Be(($"pedido-{request.RequestId}", "+1"));
            await ShouldHaveScoreAsync(site, 1);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-09")]
    public async Task Quem_nao_entrou_nao_vota()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Song]);
        var request = await site.RequestAsync(7, Song);
        using var stranger = site.Phone();
        using var forger = site.Phone();
        forger.SetCookie(GuestPhone.SessionCookie, new string('A', 43));

        (await stranger.SendAsync(VoteOn(request), ("valor", 1))).ShouldGoTo("/b/rock");
        (await forger.SendAsync(VoteOn(request), ("valor", 1))).ShouldGoTo("/b/rock");
        await ShouldHaveScoreAsync(site, 0);

        // E quem entrou vota com o mesmo envio
        await site.EnterAsync(stranger, 12);
        (await stranger.SendAsync(VoteOn(request), ("valor", 1))).ShouldGoTo($"/b/rock/fila#pedido-{request.RequestId}");
        await ShouldHaveScoreAsync(site, 1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-09")]
    public async Task O_aviso_de_privacidade_diz_quem_ve_os_votos()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        (await phone.GetAsync("/privacidade")).ShouldBeOk().Section("O que guardamos").Should().EndWith(
            "as buscas que não acharam nada. Guardamos também os votos da sua comanda. Os outros clientes veem só o saldo de cada música; a "
            + "equipe do bar vê quem votou contra.");
    }

    private static string VoteOn(QueueItem request) => $"/b/rock/pedidos/{request.RequestId}/voto";

    private static async Task ShouldHaveScoreAsync(GuestSite site, int expected) =>
        (await site.QueueAsync()).Next.Should().ContainSingle(item => item.Media.Title == Song).Which.Score.Should().Be(expected);

    private static async Task<PanelClient> EnterAsStaffAsync(GuestSite site)
    {
        var password = await site.Factory.CreateStaffAsync("rock", "ana", "Ana");
        var session = await site.Factory.OpenPanelSessionAsync("ana", password);
        var panel = new PanelClient(site.Factory.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = false }));
        panel.Http.UseSession(AccessPolicies.Staff, session.Token);
        return panel;
    }
}
