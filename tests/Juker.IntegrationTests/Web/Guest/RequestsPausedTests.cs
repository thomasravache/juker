using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Com os pedidos pausados ou a comanda bloqueada, a faixa e o erro da ação não repetem o mesmo texto (SPEC-0049 e SPEC-0052, seção 3).</summary>
[Trait("Category", "Integration")]
public sealed class RequestsPausedTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0049:IT-02")]
    public async Task Quem_tenta_pedir_le_que_os_pedidos_estao_pausados_uma_vez_so()
    {
        // Dado a comanda 12, que já pediu uma música, e os pedidos pausados
        var message = QueueErrors.RequestsPaused.Message;
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        var request = await site.RequestAsync(12, "Evidências", phone.Device);
        await site.RemoveOwnAsync(request);
        await site.AcceptRequestsAsync(false);

        // Quando ela só abre Buscar, então a faixa avisa
        var open = (await phone.GetAsync("/b/rock/buscar")).ShouldBeOk();
        ShouldSayOnce(open, message);
        open.Alerts.Should().BeEmpty();

        // Quando ela pede por Buscar e por Minhas, então fica só o erro
        var song = request.Media.MediaId;
        foreach (var origin in new (string, object)[] { ("q", "evidencias"), ("origem", "minhas") })
        {
            var refused = await phone.SendAsync("/b/rock/pedidos", ("mediaId", song), origin);
            refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
            refused.Alerts.Should().Equal(message);
            ShouldSayOnce(refused, message);
        }

        // E, quando o erro é outro, a faixa continua
        var other = await phone.SendAsync("/b/rock/pedidos", ("mediaId", "abc"));
        other.Alerts.Should().Equal(QueueErrors.MediaNotFound.Message);
        ShouldSayOnce(other, message);
    }

    [Theory]
    [InlineData("/b/rock/youtube", "q", "Boate Azul")]
    [InlineData("/b/rock/link", "link", "https://youtu.be/abcDEF123_-")]
    [Trait("Spec", "SPEC-0049:IT-02")]
    public async Task Comanda_bloqueada_que_tenta_uma_acao_le_o_motivo_uma_vez_so(string action, string field, string value)
    {
        // Dado a comanda 12 bloqueada, num bar que aceita músicas do YouTube
        var message = QueueErrors.ComandaBlocked.Message;
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var phone = await site.EnterAsync(12);
        await site.BlockAsync(12);

        // Quando ela tenta mesmo assim, então fica só o erro
        var refused = await phone.SendAsync(action, (field, value));
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts.Should().Equal(message);
        ShouldSayOnce(refused, message);
    }

    [Fact]
    [Trait("Spec", "SPEC-0049:IT-02")]
    [Trait("Spec", "SPEC-0052:IT-01")]
    public async Task Comanda_bloqueada_que_tenta_sair_ou_votar_le_o_motivo_so_na_faixa_da_Fila()
    {
        // Dado a comanda 12 bloqueada, com uma música da 7 esperando
        var message = QueueErrors.ComandaBlocked.Message;
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        var vote = $"/b/rock/pedidos/{(await site.RequestAsync(7, "Evidências")).RequestId}/voto";
        await site.BlockAsync(12);
        var fragment = (await phone.GetAsync("/b/rock/fila/trecho")).ShouldBeOk();
        ShouldSayOnce(fragment, message);

        // Quando ela tenta sair e votar, então a Fila volta sem erro, e o motivo é o do trecho ao vivo
        foreach (var action in new[] { "/b/rock/sair", vote })
        {
            var refused = await phone.SendAsync(action, ("valor", 1));
            refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
            refused.Alerts.Should().BeEmpty("a faixa já diz por que {0} não vale", action);
            ShouldSayOnce(refused, message);
            refused.Text.Should().Contain(fragment.Text);
            refused.Cookies.Should().BeEmpty();
        }

        // E a sessão continua aberta
        (await site.WhoIsAsync(phone.Session))!.Comanda.Should().Be(12);

        // E, quando o erro é outro, ele aparece, e a faixa continua
        var other = await phone.SendAsync(vote, ("valor", "abc"));
        other.Alerts.Should().Equal("Voto inválido.");
        ShouldSayOnce(other, message);
    }

    private static void ShouldSayOnce(GuestPage page, string message) =>
        page.Text.Split(message).Should().HaveCount(2, "o aviso aparece uma vez. A página diz: {0}", page.Text);
}
