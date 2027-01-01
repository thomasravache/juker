using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

[Trait("Category", "Unit")]
public sealed class VenueRulesTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 1000;

    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    // 2030-01-04 é sexta-feira; 2030-01-05, sábado.
    [Theory]
    [InlineData("06:00", "2030-01-05T05:59:00-03:00", "2030-01-04")]
    [InlineData("06:00", "2030-01-05T06:00:00-03:00", "2030-01-05")]
    [InlineData("06:00", "2030-01-04T23:00:00-03:00", "2030-01-04")]
    [InlineData("04:30", "2030-01-05T04:29:00-03:00", "2030-01-04")]
    [InlineData("04:30", "2030-01-05T04:30:00-03:00", "2030-01-05")]
    [InlineData("04:30", "2030-01-04T23:00:00-03:00", "2030-01-04")]
    [Trait("Spec", "SPEC-0032:UT-01")]
    public void A_noite_muda_na_hora_da_virada_do_bar(string cutoff, string instant, string night)
    {
        // Dado as regras de um bar com esta virada
        var rules = Rules(TimeOnly.Parse(cutoff, CultureInfo.InvariantCulture));
        var moment = DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
        var expected = DateOnly.Parse(night, CultureInfo.InvariantCulture);

        // Quando NightOf recebe o instante, então devolve a noite esperada, esteja ele escrito em São Paulo ou em UTC
        rules.NightOf(moment).Should().Be(expected);
        rules.NightOf(moment.ToUniversalTime()).Should().Be(expected);
    }

    [Theory]
    [InlineData("2030-01-04T23:00:00-03:00")]
    [InlineData("2030-01-05T05:59:00-03:00")]
    [Trait("Spec", "SPEC-0032:UT-02")]
    public void A_noite_de_sexta_acaba_no_sabado_as_seis_de_Sao_Paulo(string instant)
    {
        // Dado a virada às 06:00
        var rules = Rules(new TimeOnly(6, 0));
        var moment = DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
        var saturdayAtSix = new DateTimeOffset(2030, 1, 5, 6, 0, 0, SaoPaulo);

        // Quando NightEndsAt recebe o instante, então devolve sábado às 06:00, no horário de São Paulo
        rules.NightEndsAt(moment).Should().BeExactly(saturdayAtSix);
        rules.NightEndsAt(moment.ToUniversalTime()).Should().BeExactly(saturdayAtSix);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(150, true)]
    [InlineData(300, true)]
    [InlineData(0, false)]
    [InlineData(301, false)]
    [InlineData(-5, false)]
    [Trait("Spec", "SPEC-0032:UT-03")]
    public void Comanda_so_e_aceita_dentro_da_faixa(int comanda, bool accepted)
    {
        // Dado a faixa de comandas 1–300, quando a comanda é conferida, então vale só o que está na faixa
        Rules(new TimeOnly(6, 0)).AcceptsComanda(comanda).Should().Be(accepted);
    }

    // As buscas por comanda, os gêneros do bar, a caixa "de qualquer gênero" e se o bar tem músicas de fora.
    [Theory]
    [InlineData(5, Genres.None, false, true)]
    [InlineData(1, Genres.None, true, true)]
    [InlineData(1, Genres.Rock, true, true)]
    [InlineData(5, Genres.Rock | Genres.Pop, true, true)]
    [InlineData(5, Genres.Rock, false, false)]
    [InlineData(1, Genres.Rock | Genres.Pop, false, false)]
    [InlineData(0, Genres.None, false, false)]
    [InlineData(0, Genres.None, true, false)]
    [InlineData(0, Genres.Rock, false, false)]
    [InlineData(0, Genres.Rock, true, false)]
    [Trait("Spec", "SPEC-0057:UT-01")]
    public void Musica_de_fora_pede_busca_e_ou_nenhum_genero_ou_a_de_qualquer_genero(int searches, Genres genres, bool ofAnyGenre, bool has)
    {
        // Dado as regras de um bar, quando se pergunta se ele tem músicas de fora, então as três contam juntas
        var rules = Rules(new TimeOnly(6, 0)) with
        {
            ExternalSearchesPerComanda = searches,
            Genres = genres,
            ExternalSongsOfAnyGenre = ofAnyGenre,
        };

        rules.HasExternalSongs.Should().Be(has);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:UT-05")]
    public void A_noite_nunca_volta_no_tempo_e_todo_instante_vem_antes_do_fim_dela()
    {
        // Dado pares de instantes de 2020 a 2040 e viradas de 00:00 a 12:00
        NightCases.Array[Cases].Sample(
            cases =>
            {
                foreach (var (cutoff, one, other) in cases)
                {
                    var rules = Rules(cutoff);
                    var (earlier, later) = one <= other ? (one, other) : (other, one);

                    // Então a ordem das noites acompanha a dos instantes
                    rules.NightOf(earlier).Should().BeOnOrBefore(
                        rules.NightOf(later), "virada {0}, instantes {1:O} e {2:O}", cutoff, earlier, later);

                    // E o instante vem antes do fim da própria noite
                    rules.NightEndsAt(earlier).Should().BeAfter(earlier, "virada {0}, instante {1:O}", cutoff, earlier);
                    rules.NightEndsAt(later).Should().BeAfter(later, "virada {0}, instante {1:O}", cutoff, later);
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: cases => $"{cases.Length} casos");
    }

    private static Gen<(TimeOnly Cutoff, DateTimeOffset One, DateTimeOffset Other)> NightCases { get; } =
        from minutes in Gen.Int[0, 12 * 60]
        let cutoff = TimeOnly.MinValue.AddMinutes(minutes)
        from one in Instants(cutoff)
        from other in Gen.OneOf(Instants(cutoff), NearTo(one))
        select (cutoff, one, other);

    // Qualquer instante, ou um colado na virada: um tick antes, nela e um tick depois.
    private static Gen<DateTimeOffset> Instants(TimeOnly cutoff)
    {
        var first = new DateOnly(2020, 1, 1);
        var last = new DateOnly(2040, 12, 31);
        var anywhere = Gen.Long[Midnight(first).Ticks, Midnight(last).Ticks].Select(ticks => new DateTimeOffset(ticks, SaoPaulo));
        var atCutoff = Gen.Select(
            Gen.Int[first.DayNumber, last.DayNumber],
            Gen.Long[-1, 1],
            (day, ticks) => new DateTimeOffset(DateOnly.FromDayNumber(day).ToDateTime(cutoff), SaoPaulo).AddTicks(ticks));
        return Gen.OneOf(anywhere, atCutoff).Select(instant => instant.ToUniversalTime());
    }

    // Até dois dias depois: pares da mesma noite e de noites vizinhas.
    private static Gen<DateTimeOffset> NearTo(DateTimeOffset instant) =>
        Gen.Long[0, TimeSpan.FromDays(2).Ticks].Select(instant.AddTicks);

    private static DateTime Midnight(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);

    private static VenueRules Rules(TimeOnly cutoff) => new() { ComandaMin = 1, ComandaMax = 300, NightCutoff = cutoff };
}
