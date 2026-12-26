using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Security;
using Juker.IntegrationTests.Sessions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Remover um pedido, parar de receber pedidos e recomeçar a fila.</summary>
[Trait("Category", "Integration")]
public sealed class QueueControlTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0023:IT-05")]
    public async Task Remover_tira_quem_espera_e_recusa_a_que_toca_e_a_que_nao_existe()
    {
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var waiting = await site.RequestAsync(7, "Boate Azul");
        await site.RequestAsync(30, "Tempo Perdido");
        using var ana = await site.EnterAsync();

        (await ana.SendAsync($"/admin/fila/{waiting.RequestId}/remover")).ShouldGoTo("/admin");
        (await ana.OpenAsync()).Rows.Should().ContainSingle().Which.Should().ContainAll("Tempo Perdido", "Comanda 30");

        // O que já saiu e o que já toca têm o mesmo texto; a tela recusada mostra a fila como está
        foreach (var late in new[] { waiting, playing })
        {
            var refused = (await ana.SendAsync($"/admin/fila/{late.RequestId}/remover")).ShouldRefuse("Essa música não está mais esperando.");
            refused.Rows.Should().ContainSingle().Which.Should().Contain("Tempo Perdido");
        }

        (await ana.SendAsync($"/admin/fila/{Guid.NewGuid()}/remover")).ShouldRefuse("Esse pedido não existe.");
        await site.ShouldPlayAsync("Evidências", "Tempo Perdido");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-05")]
    public async Task Remover_com_o_endereco_malformado_e_pagina_que_nao_existe()
    {
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        await site.RequestAsync(12, "Evidências");
        using var ana = await site.EnterAsync();

        using var response = await ana.PostAsync("/admin/fila/abc/remover");

        await response.ShouldBeBareAsync(HttpStatusCode.NotFound);
        await site.ShouldPlayAsync(null, "Evidências");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-05")]
    public async Task Pausar_pedidos_vale_ate_voltar_a_receber_e_valor_estranho_nao_muda_nada()
    {
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        using var ana = await site.EnterAsync();

        // Estranho com o bar recebendo, e depois com ele parado
        await ShouldReceiveAsync("x", receives: true);
        await ShouldReceiveAsync("0", receives: false);
        (await site.TryRequestAsync(7, "Boate Azul")).Error.Should().Be(QueueErrors.RequestsPaused);
        foreach (var strange in new[] { "x", "", "2", "true" })
        {
            await ShouldReceiveAsync(strange, receives: false);
        }

        await ShouldReceiveAsync("1", receives: true);
        await site.RequestAsync(7, "Boate Azul");

        async Task ShouldReceiveAsync(string value, bool receives)
        {
            (await ana.SendAsync("/admin/pedidos", ("aceitar", value))).ShouldGoTo("/admin");
            var text = (await ana.OpenAsync()).Text;
            text.Contains("Pedidos pausados.", StringComparison.Ordinal).Should().Be(!receives, "aceitar={0}", value);
            text.Contains("Voltar a receber pedidos", StringComparison.Ordinal).Should().Be(!receives, "aceitar={0}", value);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-08")]
    public async Task Recomecar_tira_os_pedidos_encerra_as_entradas_e_troca_o_codigo_sem_parar_a_musica()
    {
        // Dado três comandas dentro do bar, três pedidos esperando e uma música tocando
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido", "Fio de Cabelo"]);
        var old = await site.PinAsync();
        List<string> sessions = [];
        foreach (var comanda in new[] { 12, 7, 30 })
        {
            var entered = await site.EnterAsGuestAsync(comanda, old.Pass);
            entered.Error.Should().BeNull();
            sessions.Add(entered.Value.Token);
        }

        await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var playing = (await site.QueueAsync()).Now!;
        await site.RequestAsync(7, "Boate Azul");
        await site.RequestAsync(30, "Tempo Perdido");
        await site.RequestAsync(12, "Fio de Cabelo");
        using var ana = await site.EnterAsync();

        // Quando a Ana recomeça a fila
        (await ana.SendAsync("/admin/recomecar")).ShouldGoTo("/admin");

        // Então ninguém espera, a música é a mesma e ninguém está mais dentro
        var queue = await site.QueueAsync();
        queue.Next.Should().BeEmpty();
        queue.Now!.RequestId.Should().Be(playing.RequestId);
        foreach (var session in sessions)
        {
            (await site.FindGuestAsync(session)).Should().BeNull();
        }

        // E só o código novo entra
        var renewed = await site.PinAsync();
        renewed.Pass.Should().NotBe(old.Pass);
        (await site.EnterAsGuestAsync(12, old.Pass)).Error.Should().Be(EntryErrors.PinInvalid);
        (await site.EnterAsGuestAsync(12, renewed.Pass)).Error.Should().BeNull();
        var page = await ana.OpenAsync();
        page.Text.Should().Contain($"Código da TV: {renewed.Code}");
        page.Section("Tocando agora").Should().Contain("Evidências");
        page.Section("Fila").Should().Contain("A fila está vazia");
    }
}
