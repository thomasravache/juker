using AwesomeAssertions;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A música que toca e os botões dela.</summary>
[Trait("Category", "Unit")]
public sealed class NowPlayingTests : AdminTestContext
{
    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Musica_de_comanda_tem_os_quatro_botoes_e_cada_um_leva_o_que_estava_na_tela()
    {
        var song = Bar.Request(12, "Evidências");

        var panel = DrawFragment(Bar.Quiet.Playing(song));

        var now = panel.Section("Tocando agora");
        Panel.TextOf(now).Should().ContainAll("Evidências", "Artista de Evidências", "Comanda 12")
            .And.NotContainAny("Playlist da casa", "Nada tocando agora.");
        Panel.ButtonsIn(now).Should().BeEquivalentTo("Pausar", "Pular", "Não tocar mais aqui", "Bloquear comanda 12");

        Panel.SendingOf(Panel.ButtonIn(now, "Pausar")).Action.Should().Be("/admin/pausar");
        ShouldSend(now, "Pular", "/admin/pular", ("requestId", $"{song.RequestId}"));
        ShouldSend(now, "Não tocar mais aqui", "/admin/vetar", ("mediaId", $"{song.Media.MediaId}"), ("requestId", $"{song.RequestId}"));
        ShouldSend(now, "Bloquear comanda 12", "/admin/bloquear", ("comanda", "12"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Musica_da_casa_nao_tem_comanda_para_bloquear()
    {
        var song = Bar.House("Anna Júlia");

        var now = DrawFragment(Bar.Quiet.Playing(song)).Section("Tocando agora");

        Panel.TextOf(now).Should().ContainAll("Anna Júlia", "Artista de Anna Júlia", "Playlist da casa").And.NotContain("Comanda");
        Panel.ButtonsIn(now).Should().BeEquivalentTo("Pausar", "Pular", "Não tocar mais aqui");
        ShouldSend(now, "Pular", "/admin/pular", ("requestId", $"{song.RequestId}"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Na_pausa_Pausar_vira_Continuar()
    {
        var now = DrawFragment(Bar.Quiet.Playing(Bar.House("Anna Júlia")).Paused(TimeSpan.FromMinutes(3))).Section("Tocando agora");

        Panel.ButtonsIn(now).Should().BeEquivalentTo("Continuar", "Pular", "Não tocar mais aqui");
        Panel.SendingOf(Panel.ButtonIn(now, "Continuar")).Action.Should().Be("/admin/continuar");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Nada_tocando_nao_tem_botao(bool paused)
    {
        var model = Bar.Quiet.Waiting(Bar.Request(7, "Boate Azul"));

        var now = DrawFragment(paused ? model.Paused(TimeSpan.FromMinutes(3)) : model).Section("Tocando agora");

        Panel.TextOf(now).Should().Contain("Nada tocando agora.");
        Panel.ButtonsIn(now).Should().BeEmpty();
    }

    // Pular, pausar e continuar valem no primeiro toque; as outras perguntam, com o nome da ação no botão que confirma.
    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void So_o_que_nao_tem_volta_pergunta_antes()
    {
        var model = Bar.Quiet.Playing(Bar.Request(12, "Evidências")).Waiting(Bar.Request(7, "Boate Azul")) with { BlockedComandas = [9] };
        var playing = DrawFragment(model);
        var stopped = DrawFragment(model.Paused(TimeSpan.FromMinutes(3)).NotAccepting());
        var withNotice = DrawPage(model, banned: Bar.House("Tempo Perdido").Media);

        foreach (var name in new[] { "Pular", "Pausar", "Remover", "Pausar pedidos", "Desbloquear" })
        {
            playing.QuestionOf(playing.Button(name)).Should().BeNull("{0} vale no primeiro toque", name);
        }

        stopped.QuestionOf(Panel.ButtonIn(stopped.Section("Tocando agora"), "Continuar")).Should().BeNull();
        stopped.QuestionOf(stopped.Button("Voltar a receber pedidos")).Should().BeNull();
        withNotice.QuestionOf(withNotice.Button("Desfazer")).Should().BeNull();

        ShouldAsk(playing, Panel.ButtonIn(playing.Section("Tocando agora"), "Não tocar mais aqui"), "Tirar “Evidências” do Juker neste bar?");
        ShouldAsk(playing, Panel.ButtonIn(playing.Waiting()[0], "Não tocar mais aqui"), "Tirar “Boate Azul” do Juker neste bar?");
        ShouldAsk(playing, playing.Button("Recomeçar a fila"), "Tirar todos os pedidos e pedir o código da TV de novo a todos?");
    }

    private static void ShouldSend(AngleSharp.Dom.IElement part, string button, string action, params (string Name, string Value)[] fields)
    {
        var sending = Panel.SendingOf(Panel.ButtonIn(part, button));
        sending.Action.Should().Be(action);
        foreach (var (name, value) in fields)
        {
            sending.Fields.Should().Contain(name, value);
        }
    }

    private static void ShouldAsk(Panel panel, AngleSharp.Dom.IElement button, string text)
    {
        var question = panel.QuestionOf(button);
        question.Should().NotBeNull("{0} pergunta antes", Panel.TextOf(button));
        Panel.QuestionText(question).Should().Be(text);
        question.QuerySelectorAll("form[method='dialog'] button").Select(Panel.TextOf)
            .Should().Equal(Panel.TextOf(button), "Cancelar");
    }
}
