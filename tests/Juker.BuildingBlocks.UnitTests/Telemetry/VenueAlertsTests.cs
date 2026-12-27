using AwesomeAssertions;
using Juker.Infrastructure.Telemetry;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>Quando a regra dos avisos do bar fala e quando ela se cala, com leituras de 30 em 30 s.</summary>
[Trait("Category", "Unit")]
public sealed class VenueAlertsTests
{
    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void TV_calada_avisa_aos_5_min_e_a_volta_diz_quanto_durou()
    {
        var night = new BarNight()
            .Read("21:59:30", "22:00:00")
            .Read("22:00:30", "22:07:30", BarNight.QuietSince("22:00:00"))
            .Read("22:08:00", "22:10:00");

        night.Sent.Should().Equal(
            "22:05:00 TV do Bar do Rock sem sinal há 5 min.",
            "22:08:00 Voltou ao normal no Bar do Rock (8 min).");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Nada_tocando_por_2_min_e_silencio()
    {
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", "22:06:00", BarNight.Silent);

        night.Sent.Should().Equal("22:02:00 Bar do Rock em silêncio há 2 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Musica_sem_som_por_2_min_tambem_e_silencio_mesmo_misturada_com_nada_tocando()
    {
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", "22:01:00", BarNight.NoSound)
            .Read("22:01:30", "22:06:00", BarNight.Silent);

        night.Sent.Should().Equal("22:02:00 Bar do Rock em silêncio há 2 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Uma_leitura_normal_recomeca_a_conta_do_silencio()
    {
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", "22:01:00", BarNight.Silent)
            .Read("22:01:30")
            .Read("22:02:00", "22:05:00", BarNight.Silent);

        night.Sent.Should().Equal("22:04:00 Bar do Rock em silêncio há 2 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Videos_falhando_avisam_na_primeira_leitura_e_a_volta_conta_1_min_no_minimo()
    {
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", BarNight.Failing)
            .Read("22:00:30");

        night.Sent.Should().Equal(
            "22:00:00 Os vídeos estão falhando no Bar do Rock.",
            "22:00:30 Voltou ao normal no Bar do Rock (1 min).");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Videos_falhando_antes_da_primeira_musica_tambem_comecam_a_noite()
    {
        var night = new BarNight().Read("22:00:00", BarNight.Failing);

        night.Sent.Should().Equal("22:00:00 Os vídeos estão falhando no Bar do Rock.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void TV_que_volta_sem_som_e_se_cala_de_novo_gera_cada_texto_uma_vez_e_uma_volta_so()
    {
        var night = new BarNight()
            .Read("21:59:30", "22:00:00")
            .Read("22:00:30", "22:05:30", BarNight.QuietSince("22:00:00"))
            .Read("22:06:00", "22:09:00", BarNight.NoSound)
            .Read("22:09:30", "22:19:30", BarNight.QuietSince("22:09:00"))
            .Read("22:20:00");

        night.Sent.Should().Equal(
            "22:05:00 TV do Bar do Rock sem sinal há 5 min.",
            "22:08:00 Bar do Rock em silêncio há 2 min.",
            "22:20:00 Voltou ao normal no Bar do Rock (20 min).");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Silencio_que_vira_videos_falhando_e_um_problema_so()
    {
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", "22:02:30", BarNight.NoSound)
            .Read("22:03:00", "22:06:30", BarNight.Failing)
            .Read("22:07:00");

        night.Sent.Should().Equal(
            "22:02:00 Bar do Rock em silêncio há 2 min.",
            "22:03:00 Os vídeos estão falhando no Bar do Rock.",
            "22:07:00 Voltou ao normal no Bar do Rock (7 min).");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Silencio_que_comecou_antes_dos_videos_falhando_conta_na_volta()
    {
        // Quando nada toca desde as 22:00:00 e os vídeos começam a falhar às 22:01:30, antes dos 2 min do silêncio
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", "22:01:00", BarNight.Silent)
            .Read("22:01:30", "22:02:00", BarNight.Failing)
            .Read("22:02:30");

        // Então a volta não diz menos que os 2 min do aviso de silêncio
        night.Sent.Should().Equal(
            "22:01:30 Os vídeos estão falhando no Bar do Rock.",
            "22:02:00 Bar do Rock em silêncio há 2 min.",
            "22:02:30 Voltou ao normal no Bar do Rock (2 min).");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Depois_da_volta_o_mesmo_problema_e_avisado_de_novo()
    {
        var night = new BarNight()
            .Read("22:00:00", BarNight.Failing)
            .Read("22:00:30", "22:03:00")
            .Read("22:03:30", BarNight.Failing);

        night.Sent.Should().Equal(
            "22:00:00 Os vídeos estão falhando no Bar do Rock.",
            "22:00:30 Voltou ao normal no Bar do Rock (1 min).",
            "22:03:30 Os vídeos estão falhando no Bar do Rock.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Depois_de_reiniciar_conta_desde_a_ultima_batida()
    {
        var night = new BarNight().Read("22:00:00", BarNight.QuietSince("20:58:00"));

        night.Sent.Should().Equal("22:00:00 TV do Bar do Rock sem sinal há 62 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void TV_que_nunca_falou_conta_da_primeira_leitura()
    {
        var night = new BarNight().Read("22:00:00", "22:10:00", BarNight.QuietSince(null));

        night.Sent.Should().Equal("22:05:00 TV do Bar do Rock sem sinal há 5 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Pedidos_pausados_com_a_TV_ligada_e_sem_som_ainda_sao_silencio()
    {
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", "22:06:00", reading => BarNight.NoSound(reading) with { AcceptingRequests = false });

        night.Sent.Should().Equal("22:02:00 Bar do Rock em silêncio há 2 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void TV_calada_com_os_pedidos_pausados_antes_da_primeira_musica_ou_com_a_musica_pausada_nao_avisa()
    {
        var quiet = BarNight.QuietSince("22:00:00");

        ShouldSendNothing(reading => quiet(reading) with { AcceptingRequests = false });
        ShouldSendNothing(reading => quiet(reading) with { Paused = true });
        ShouldSendNothing(reading => quiet(reading) with { SongNight = null }, startNight: false);
        ShouldSendNothing(reading => quiet(reading) with { SongNight = reading.Night.AddDays(-1) }, startNight: false);

        static void ShouldSendNothing(Func<VenueReading, VenueReading> state, bool startNight = true)
        {
            var night = new BarNight();
            if (startNight)
            {
                night.Read("21:59:30", "22:00:00");
            }

            night.Read("22:00:30", "22:10:00", state).Sent.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Com_a_musica_pausada_o_aviso_aberto_nao_fecha_nem_se_repete()
    {
        var night = new BarNight()
            .Read("22:00:00", BarNight.Failing)
            .Read("22:00:30", "22:04:30", reading => reading with { Paused = true })
            .Read("22:05:00");

        night.Sent.Should().Equal(
            "22:00:00 Os vídeos estão falhando no Bar do Rock.",
            "22:05:00 Voltou ao normal no Bar do Rock (5 min).");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Pausa_zera_a_conta_do_silencio()
    {
        // Quando há 1 min de silêncio, 10 min de pausa e silêncio de novo a partir das 22:11:30
        var night = new BarNight()
            .Read("21:59:30")
            .Read("22:00:00", "22:01:00", BarNight.Silent)
            .Read("22:01:30", "22:11:00", reading => BarNight.Silent(reading) with { Paused = true })
            .Read("22:11:30", "22:14:00", BarNight.Silent);

        // Então o aviso só sai com 2 min de silêncio depois da pausa
        night.Sent.Should().Equal("22:13:30 Bar do Rock em silêncio há 2 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Depois_das_06h00_TV_calada_com_a_musica_da_noite_passada_nao_avisa()
    {
        var night = new BarNight()
            .Read("05:55:00", "05:57:00")
            .Read("05:57:30", "06:15:00", QuietWithLastNightSong("05:57:00"));

        night.Sent.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Na_virada_o_aviso_aberto_acaba_sem_mensagem()
    {
        var night = new BarNight()
            .Read("05:45:00", "05:50:00")
            .Read("05:50:30", "06:09:30", QuietWithLastNightSong("05:50:00"))
            .Read("06:10:00", "06:15:00");

        night.Sent.Should().Equal("05:55:00 TV do Bar do Rock sem sinal há 5 min.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-01")]
    public void Bar_que_sai_da_lista_e_esquecido_sem_mensagem()
    {
        var night = new BarNight()
            .Read("21:59:30", "22:00:00")
            .Read("22:00:30", "22:05:00", BarNight.QuietSince("22:00:00"))
            .Disconnect()
            .Read("22:08:00", "22:10:00");

        night.Sent.Should().Equal("22:05:00 TV do Bar do Rock sem sinal há 5 min.");
    }

    // A TV desligada deixa na fila a música que tocava, que depois da virada é da noite anterior.
    private static Func<VenueReading, VenueReading> QuietWithLastNightSong(string hour) =>
        reading => BarNight.QuietSince(hour)(reading) with { SongNight = BarNight.NightOf(BarNight.At(hour)) };
}
