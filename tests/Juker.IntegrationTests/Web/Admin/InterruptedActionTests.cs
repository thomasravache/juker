using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>As ações de mais de um passo, com a pessoa fechando a página depois do primeiro: elas vão até o fim.</summary>
[Trait("Category", "Integration")]
public sealed class InterruptedActionTests(PostgresFixture db)
{
    [Theory]
    [InlineData("Boate Azul")]
    [InlineData("Evidências")]
    [Trait("Spec", "SPEC-0023:IT-06")]
    public async Task Vetar_interrompido_nao_deixa_a_musica_vetada_na_fila_nem_tocando(string title)
    {
        // Dado Evidências tocando e as outras duas esperando
        using var connection = new ConnectionStub();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.ConfigureServices(services =>
            LeavingModule<ICatalogModule>.Register(services, nameof(ICatalogModule.SetBannedAsync), connection)));
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var waiting = await site.RequestAsync(7, "Boate Azul");
        await site.RequestAsync(30, "Tempo Perdido");
        using var ana = await site.EnterAsync();
        var item = string.Equals(title, playing.Media.Title, StringComparison.Ordinal) ? playing : waiting;

        // Quando a Ana veta uma delas e a conexão cai com o veto já gravado
        await ana.SendAsync("/admin/vetar", ("mediaId", item.Media.MediaId), ("requestId", item.RequestId));

        // Então ela também saiu da fila
        (await site.PlayableAsync()).Should().HaveCount(2).And.NotContain(title);
        var queue = await site.QueueAsync();
        queue.Next.Prepend(queue.Now!).Select(left => left.Media.Title).Should().NotContain(title).And.Contain("Tempo Perdido");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-08")]
    public async Task Recomecar_interrompido_nao_deixa_o_codigo_novo_com_a_fila_antiga()
    {
        using var connection = new ConnectionStub();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.ConfigureServices(services =>
            LeavingModule<ISessionsModule>.Register(services, nameof(ISessionsModule.ResetAsync), connection)));
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        await site.RequestAsync(12, "Evidências");
        await site.RequestAsync(7, "Boate Azul");
        var old = await site.PinAsync();
        using var ana = await site.EnterAsync();

        // Quando a conexão cai com o código já trocado
        await ana.SendAsync("/admin/recomecar");

        // Então a fila também foi embora
        (await site.PinAsync()).Pass.Should().NotBe(old.Pass);
        await site.ShouldPlayAsync(null);
    }
}
