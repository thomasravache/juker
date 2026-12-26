using AwesomeAssertions;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A fila, os controles dela e as comandas bloqueadas.</summary>
[Trait("Category", "Unit")]
public sealed class QueueTests : AdminTestContext
{
    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Cada_pedido_mostra_posicao_musica_comanda_hora_do_bar_e_os_tres_botoes()
    {
        var (first, second) = (Bar.Request(12, "Evidências", "00:47"), Bar.Request(7, "Boate Azul", "00:05"));

        var rows = DrawFragment(Bar.Quiet.Waiting(first, second)).Waiting();

        rows.Should().HaveCount(2);
        Panel.TextOf(rows[0]).Should().ContainAll("1ª", "Evidências", "Artista de Evidências", "Comanda 12", "21h47");
        Panel.TextOf(rows[1]).Should().ContainAll("2ª", "Boate Azul", "Artista de Boate Azul", "Comanda 7", "21h05");
        foreach (var (row, request) in rows.Zip([first, second]))
        {
            var block = $"Bloquear comanda {request.Comanda}";
            Panel.ButtonsIn(row).Should().BeEquivalentTo("Remover", "Não tocar mais aqui", block);
            Panel.SendingOf(Panel.ButtonIn(row, "Remover")).Action.Should().Be($"/admin/fila/{request.RequestId}/remover");
            var (ban, fields) = Panel.SendingOf(Panel.ButtonIn(row, "Não tocar mais aqui"));
            ban.Should().Be("/admin/vetar");
            fields.Should().Contain("mediaId", $"{request.Media.MediaId}").And.Contain("requestId", $"{request.RequestId}");
            var (blocking, comanda) = Panel.SendingOf(Panel.ButtonIn(row, block));
            blocking.Should().Be("/admin/bloquear");
            comanda.Should().Contain("comanda", $"{request.Comanda}");
        }
    }

    [Theory]
    [InlineData("America/Sao_Paulo", "21h47")]
    [InlineData("America/Manaus", "20h47")]
    [InlineData("America/Noronha", "22h47")]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void A_hora_do_pedido_e_a_do_fuso_do_bar(string timeZone, string hour)
    {
        var model = Bar.Quiet.Waiting(Bar.Request(12, "Evidências", "00:47")) with { TimeZoneId = timeZone };

        Panel.TextOf(DrawFragment(model).Waiting()[0]).Should().Contain(hour);
    }

    [Theory]
    [InlineData("12:05", "9h05")]
    [InlineData("03:00", "0h00")]
    [InlineData("13:09", "10h09")]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Antes_das_10h_a_hora_nao_ganha_zero_na_frente(string utc, string hour)
    {
        var row = DrawFragment(Bar.Quiet.Waiting(Bar.Request(12, "Evidências", utc))).Waiting()[0];

        Panel.TextOf(row).Should().MatchRegex($@"(?<!\d){hour}(?!\d)");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Sem_pedidos_a_fila_diz_que_esta_vazia()
    {
        var empty = DrawFragment(Bar.Quiet.Playing(Bar.House("Anna Júlia")));
        Panel.TextOf(empty.Section("Fila")).Should().Contain("A fila está vazia");
        empty.Buttons.Should().NotContain("Remover");

        DrawFragment(Bar.Quiet.Waiting(Bar.Request(7, "Boate Azul"))).Text.Should().NotContain("A fila está vazia");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Pausar_pedidos_so_aparece_enquanto_o_bar_aceita(bool accepting)
    {
        var panel = DrawFragment(accepting ? Bar.Quiet : Bar.Quiet.NotAccepting());

        panel.Buttons.Should().Contain("Recomeçar a fila").And.ContainSingle(name => name == "Pausar pedidos" || name == "Voltar a receber pedidos")
            .Which.Should().Be(accepting ? "Pausar pedidos" : "Voltar a receber pedidos");
        if (accepting)
        {
            var (action, fields) = Panel.SendingOf(panel.Button("Pausar pedidos"));
            action.Should().Be("/admin/pedidos");
            fields.Should().Contain("aceitar", "0");
        }

        Panel.SendingOf(panel.Button("Recomeçar a fila")).Action.Should().Be("/admin/recomecar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Com_60_pedidos_os_controles_vem_antes_da_fila()
    {
        var panel = DrawFragment(Bar.Quiet.Waiting([.. Enumerable.Range(1, 60).Select(number => Bar.Request(number, $"Música {number}"))]));

        panel.Waiting().Should().HaveCount(60);
        var firstRow = panel.Buttons.ToList().IndexOf("Remover");
        panel.Buttons.Take(firstRow).Should().Contain(["Pausar pedidos", "Recomeçar a fila"]);
        panel.Buttons.Skip(firstRow).Should().NotContain(["Pausar pedidos", "Recomeçar a fila"]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Comandas_bloqueadas_aparecem_com_Desbloquear_e_sem_nenhuma_a_parte_some()
    {
        DrawFragment(Bar.Quiet).FindSection("Comandas bloqueadas").Should().BeNull();

        var blocked = DrawFragment(Bar.Quiet with { BlockedComandas = [7, 112] }).Section("Comandas bloqueadas");

        Panel.TextOf(blocked).Should().MatchRegex(@"\b7\b.*Desbloquear.*\b112\b.*Desbloquear");
        var sendings = blocked.QuerySelectorAll("button").Select(Panel.SendingOf).ToList();
        sendings.Should().OnlyContain(sending => sending.Action == "/admin/desbloquear");
        sendings.Select(sending => sending.Fields["comanda"]).Should().Equal("7", "112");
    }
}
