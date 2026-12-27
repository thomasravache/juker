using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>O silêncio e a música parada no meio (SPEC-0039, seção 6). Horas são de São Paulo, na noite de 2030-01-01.</summary>
[Trait("Category", "Unit")]
public sealed class NightSoundTests
{
    private static readonly VenueRules Rules = new() { ComandaMin = 1, ComandaMax = 300 };
    private static readonly TimeSpan FourMinutes = TimeSpan.FromMinutes(4);
    private static readonly Silence None = new(TimeSpan.Zero, TimeSpan.Zero);

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void A_noite_de_exemplo_tem_2_min_40_s_no_maior_silencio_e_2_min_55_s_no_total() => NightSound
        .SilenceOf(
        [
            Song("20:00:00", "20:04:00"),
            Song("20:04:05", "20:08:45"),
            Song("20:09:00", "20:10:00", FinishReason.Skipped),
            Song("20:10:02", "20:10:14", FinishReason.Failed),
            Song("20:12:40", "20:16:40"),
            Song("20:16:50", "20:20:00"),
        ])
        .Should().Be(new Silence(new TimeSpan(0, 2, 40), new TimeSpan(0, 2, 55)));

    [Theory]
    [InlineData("20:04:10", 0)]
    [InlineData("20:04:10.001", 10_001)]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void So_o_intervalo_que_passa_de_10_s_conta_e_conta_inteiro(string nextStart, int milliseconds)
    {
        var silence = TimeSpan.FromMilliseconds(milliseconds);

        NightSound.SilenceOf([Song("20:00:00", "20:04:00"), Song(nextStart, "20:08:00")]).Should().Be(new Silence(silence, silence));
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void A_que_falhou_fica_dentro_do_intervalo_entre_as_que_soaram()
    {
        // 8 s antes dela, 12 s com ela e 9 s depois: nenhum pedaço passaria sozinho dos 10 s, mas são 29 s sem música
        var silence = TimeSpan.FromSeconds(29);

        NightSound
            .SilenceOf([Song("20:00:00", "20:04:00"), Song("20:04:08", "20:04:20", FinishReason.Failed), Song("20:04:29", "20:08:00")])
            .Should().Be(new Silence(silence, silence));
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void Antes_da_primeira_que_soou_e_depois_da_ultima_nao_ha_silencio()
    {
        NightSound
            .SilenceOf(
            [
                Song("20:00:00", "20:00:12", FinishReason.Failed),
                Song("20:05:00", "20:09:00"),
                Song("20:15:00", "20:15:12", FinishReason.Failed),
            ])
            .Should().Be(None);
        NightSound.SilenceOf([Song("20:00:00", "20:04:00")]).Should().Be(None);
        NightSound.SilenceOf([]).Should().Be(None);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void O_silencio_antes_da_que_toca_agora_ja_conta()
    {
        var silence = TimeSpan.FromSeconds(20);

        NightSound.SilenceOf([Song("20:00:00", "20:04:00"), Playing("20:04:20")]).Should().Be(new Silence(silence, silence));
    }

    [Theory]
    [InlineData("20:42:00", FinishReason.Played, 38 * 60_000)]
    [InlineData("20:04:10", FinishReason.Played, 0)]
    [InlineData("20:04:10.001", FinishReason.Played, 10_001)]
    [InlineData("20:20:00", FinishReason.Skipped, 16 * 60_000)]
    [InlineData("20:01:00", FinishReason.Skipped, 0)]
    [InlineData("20:42:00", FinishReason.Failed, 0)]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void A_musica_de_4_min_que_comecou_as_20h_e_parou_no_meio_conta_o_tempo_a_mais(
        string finishedAt, FinishReason reason, int milliseconds) =>
        NightSound.StalledTimeOf([Song("20:00:00", finishedAt, reason)], Rules).Should().Be(TimeSpan.FromMilliseconds(milliseconds));

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void O_tempo_parado_de_duas_musicas_se_soma() => NightSound
        .StalledTimeOf([Song("20:00:00", "20:42:00"), Song("20:42:05", "21:02:05", FinishReason.Skipped)], Rules)
        .Should().Be(TimeSpan.FromMinutes(54));

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-01")]
    public void Nao_ha_tempo_parado_na_que_ainda_toca_nem_na_que_acabou_em_outra_noite()
    {
        // A que toca está há 42 min no ar: só depois do fim dá para saber
        NightSound.StalledTimeOf([Playing("20:00:00")], Rules).Should().Be(TimeSpan.Zero);

        // Das 05:50 às 06:32, com a virada no meio
        NightSound.StalledTimeOf([new PlayedSong(At("05:50:00", day: 2), At("06:32:00", day: 2), FinishReason.Played, FourMinutes)], Rules)
            .Should().Be(TimeSpan.Zero);
        NightSound.StalledTimeOf([], Rules).Should().Be(TimeSpan.Zero);
    }

    private static PlayedSong Song(string startedAt, string finishedAt, FinishReason reason = FinishReason.Played) =>
        new(At(startedAt), At(finishedAt), reason, FourMinutes);

    private static PlayedSong Playing(string startedAt) => new(At(startedAt), FinishedAt: null, Reason: null, FourMinutes);

    private static DateTimeOffset At(string hour, int day = 1) =>
        new(new DateOnly(2030, 1, day), TimeOnly.Parse(hour, CultureInfo.InvariantCulture), TimeSpan.FromHours(-3));
}
