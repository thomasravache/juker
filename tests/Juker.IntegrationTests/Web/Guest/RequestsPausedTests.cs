using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Com os pedidos pausados, a faixa e o erro da ação não repetem o mesmo texto (SPEC-0049, seção 3).</summary>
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
        ShouldSayOnce(open);
        open.Alerts.Should().BeEmpty();

        // Quando ela pede por Buscar e por Minhas, então fica só o erro
        var song = request.Media.MediaId;
        foreach (var origin in new (string, object)[] { ("q", "evidencias"), ("origem", "minhas") })
        {
            var refused = await phone.SendAsync("/b/rock/pedidos", ("mediaId", song), origin);
            refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
            refused.Alerts.Should().Equal(message);
            ShouldSayOnce(refused);
        }

        // E, quando o erro é outro, a faixa continua
        var other = await phone.SendAsync("/b/rock/pedidos", ("mediaId", "abc"));
        other.Alerts.Should().Equal(QueueErrors.MediaNotFound.Message);
        ShouldSayOnce(other);

        void ShouldSayOnce(GuestPage page) =>
            page.Text.Split(message).Should().HaveCount(2, "o aviso aparece uma vez. A página diz: {0}", page.Text);
    }
}
