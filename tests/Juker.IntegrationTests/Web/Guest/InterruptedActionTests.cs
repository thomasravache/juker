using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Trocar de número e sair, com a pessoa fechando a página no meio: vão até o fim.</summary>
[Trait("Category", "Integration")]
public sealed class InterruptedActionTests(PostgresFixture db)
{
    [Theory]
    [InlineData(nameof(ISessionsModule.EnterAsync))]
    [InlineData(nameof(IQueueModule.GetAsync))]
    [InlineData(nameof(IQueueModule.RemoveOwnAsync))]
    [Trait("Spec", "SPEC-0024:IT-08")]
    public async Task Trocar_de_numero_interrompido_nao_deixa_na_fila_os_pedidos_do_antigo(string leavesAfter)
    {
        // Dado dois pedidos deste aparelho e um de outro, todos da comanda 12
        using var person = new DepartingPerson();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.ConfigureServices(person.Register));
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido"]);
        using var phone = await site.EnterAsync(12);
        var old = phone.Session;
        await site.RequestAsync(12, "Evidências", phone.Device);
        await site.RequestAsync(12, "Boate Azul", phone.Device);
        await site.RequestAsync(12, "Tempo Perdido");
        var pin = await site.PinAsync();

        // Quando ele entra como 13 e a conexão cai no meio
        person.LeavesAfter = leavesAfter;
        await phone.SendAsync("/b/rock", ("comanda", 13), ("codigo", pin.Code));
        person.LeavesAfter = null;

        // Então a entrada antiga acabou, e os pedidos dela saíram
        (await site.WhoIsAsync(old)).Should().BeNull();
        (await site.WaitingAsync()).Should().Equal("Tempo Perdido");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-10")]
    public async Task Sair_interrompido_encerra_a_sessao()
    {
        using var person = new DepartingPerson();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.ConfigureServices(person.Register));
        using var phone = await site.EnterAsync(12);
        var session = phone.Session;
        (await site.WhoIsAsync(session)).Should().NotBeNull();

        // Quando a conexão cai antes de a sessão ser encerrada, já com o bloqueio conferido
        person.LeavesAfter = nameof(IComandaBlocks.IsBlockedAsync);
        await phone.SendAsync("/b/rock/sair");

        // Então o cookie que ficou no celular não vale mais
        (await site.WhoIsAsync(session)).Should().BeNull();
    }
}
