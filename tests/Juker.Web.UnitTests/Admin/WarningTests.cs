using AwesomeAssertions;
using Juker.Modules.Playback.Contracts;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>As faixas e os avisos: cada situação mostra o texto dela, e nenhum outro.</summary>
[Trait("Category", "Unit")]
public sealed class WarningTests : AdminTestContext
{
    private const string SongPaused = "Música pausada há";
    private const string RequestsPaused = "Pedidos pausados.";
    private const string NoHousePlaylist =
        "Sem playlist da casa: a TV fica em silêncio quando não há pedidos. Fale com quem instalou o Juker.";

    private static readonly Dictionary<PlayerProblem, string> Problems = new()
    {
        [PlayerProblem.SoundBlocked] =
            "A TV está sem som. Aperte Enter no teclado do computador da TV ou desligue e ligue esse computador.",
        [PlayerProblem.PlayerNotReady] =
            "O vídeo não abriu na TV. Ela vai tentar de novo sozinha. Se não voltar em 1 minuto, desligue e ligue o computador da TV.",
        [PlayerProblem.VideosFailing] =
            "Os últimos vídeos falharam. A TV tenta de novo a cada 30 segundos. Se a internet do bar estiver boa, desligue e ligue o computador da TV.",
        [PlayerProblem.NotAdvancing] =
            "A música está parada. Se for propaganda, espere. Se não voltar em 1 minuto, toque em Pular.",
    };

    public static TheoryData<PlayerProblem> EveryProblem => [.. Enum.GetValues<PlayerProblem>()];

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Noite_normal_nao_tem_aviso()
    {
        var panel = DrawFragment(Bar.Quiet);

        panel.Text.Should().Contain("TV ligada");
        WarningsIn(panel).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(EveryProblem))]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Problema_da_TV_ligada_diz_o_que_fazer(PlayerProblem problem) =>
        WarningsIn(DrawFragment(Bar.Quiet.WithTv(Bar.TvOn with { Problem = problem }))).Should().Equal(Problems[problem]);

    [Theory]
    [MemberData(nameof(EveryProblem))]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Com_a_TV_sem_sinal_ou_desconectada_o_problema_nao_aparece(PlayerProblem problem)
    {
        var lost = DrawFragment(Bar.Quiet.WithTv(Bar.TvLost with { Problem = problem }));
        WarningsIn(lost).Should().BeEmpty();
        lost.Text.Should().Contain("TV sem sinal há 12 min.");

        var none = DrawFragment(Bar.Quiet.WithTv(Bar.TvLost with { Connected = false, Problem = problem }));
        WarningsIn(none).Should().BeEmpty();
        none.Text.Should().Contain("Nenhuma TV conectada.");
    }

    [Theory]
    [InlineData(40, 1)]
    [InlineData(119, 1)]
    [InlineData(7 * 60, 7)]
    [InlineData((7 * 60) + 59, 7)]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Musica_pausada_diz_ha_quanto_tempo_e_tem_Continuar(int secondsAgo, int minutes)
    {
        var panel = DrawFragment(Bar.Quiet.Paused(TimeSpan.FromSeconds(secondsAgo)));

        WarningsIn(panel).Should().Equal(SongPaused);
        panel.Text.Should().Contain($"{SongPaused} {minutes} min.");
        Panel.SendingOf(panel.Button("Continuar")).Action.Should().Be("/admin/continuar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Pausa_sem_a_hora_conta_1_minuto()
    {
        var model = Bar.Quiet.WithTv(Bar.TvOn with { Paused = true, PausedAt = null });

        DrawFragment(model).Text.Should().Contain($"{SongPaused} 1 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Pedidos_pausados_tem_Voltar_a_receber_pedidos()
    {
        var panel = DrawFragment(Bar.Quiet.NotAccepting());

        WarningsIn(panel).Should().Equal(RequestsPaused);
        var (action, fields) = Panel.SendingOf(panel.Button("Voltar a receber pedidos"));
        action.Should().Be("/admin/pedidos");
        fields.Should().Contain("aceitar", "1");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Sem_playlist_da_casa_avisa_do_silencio() =>
        WarningsIn(DrawFragment(Bar.Quiet with { HasHousePlaylist = false })).Should().Equal(NoHousePlaylist);

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-02")]
    public void Tudo_junto_aparece_na_ordem_da_tela()
    {
        var tv = Bar.TvOn with { Problem = PlayerProblem.SoundBlocked };
        NowModel model = (Bar.Quiet with { HasHousePlaylist = false, BlockedComandas = [9] })
            .WithTv(tv).Paused(TimeSpan.FromMinutes(7)).NotAccepting().Waiting(Bar.Request(7, "Boate Azul"));

        var text = DrawFragment(model).Text;

        string[] inOrder =
        [
            "TV ligada", SongPaused, RequestsPaused, Problems[PlayerProblem.SoundBlocked], NoHousePlaylist,
            "Tocando agora", "Recomeçar a fila", "Boate Azul", "Comandas bloqueadas",
        ];
        var places = inOrder.Select(part => text.IndexOf(part, StringComparison.Ordinal)).ToList();
        places.Should().NotContain(-1).And.BeInAscendingOrder();
    }

    /// <summary>Os avisos que aparecem, na ordem da tela.</summary>
    private static IEnumerable<string> WarningsIn(Panel panel) => new[] { SongPaused, RequestsPaused, NoHousePlaylist }
        .Concat(Problems.Values)
        .Where(warning => panel.Text.Contains(warning, StringComparison.Ordinal))
        .OrderBy(warning => panel.Text.IndexOf(warning, StringComparison.Ordinal));
}
