using System.Globalization;
using AwesomeAssertions;
using Juker.Infrastructure.Security;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Security;

[Trait("Category", "Unit")]
public sealed class AttemptLimiterTests
{
    private const int MaxKeys = 10_000;

    private static readonly DateTimeOffset Noon = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly AttemptRule FiveInTenMinutes = new("cinco-em-dez", 5, TimeSpan.FromMinutes(10));

    private readonly FakeTimeProvider _time = new(Noon);
    private readonly AttemptLimiter _limiter;

    public AttemptLimiterTests() => _limiter = new AttemptLimiter(_time);

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-03")]
    public void A_sexta_tentativa_so_passa_quando_a_primeira_sai_da_janela()
    {
        // Dado 5 reservas da chave A às 12:00:00
        Reserve(FiveInTenMinutes, "A", times: 5).Should().Be(5);

        // Então a sexta é recusada às 12:00:00 e às 12:09:59
        _limiter.TryReserve(FiveInTenMinutes, "A").Should().BeFalse();
        _time.SetUtcNow(Noon + new TimeSpan(0, 9, 59));
        _limiter.TryReserve(FiveInTenMinutes, "A").Should().BeFalse();

        // E às 12:10:00 passa; como as recusas não contaram, passam outras 4 e não mais que isso
        _time.SetUtcNow(Noon + new TimeSpan(0, 10, 0));
        Reserve(FiveInTenMinutes, "A", times: 6).Should().Be(5);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-03")]
    public void A_janela_desliza_e_cada_reserva_vence_na_propria_hora()
    {
        // Dado 3 reservas às 12:00 e 2 às 12:06
        Reserve(FiveInTenMinutes, "A", times: 3).Should().Be(3);
        _time.SetUtcNow(Noon + TimeSpan.FromMinutes(6));
        Reserve(FiveInTenMinutes, "A", times: 2).Should().Be(2);

        // Então às 12:10 só voltam as 3 primeiras, e às 12:16 as outras 2
        _time.SetUtcNow(Noon + TimeSpan.FromMinutes(10));
        Reserve(FiveInTenMinutes, "A", times: 5).Should().Be(3);
        _time.SetUtcNow(Noon + TimeSpan.FromMinutes(16));
        Reserve(FiveInTenMinutes, "A", times: 5).Should().Be(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-03")]
    public void Outra_chave_e_outra_regra_nao_sao_afetadas()
    {
        // Dado a chave A no limite
        Reserve(FiveInTenMinutes, "A", times: 6).Should().Be(5);

        // Então a chave B e a mesma chave em outra regra têm as próprias 5
        Reserve(FiveInTenMinutes, "B", times: 6).Should().Be(5);
        Reserve(FiveInTenMinutes with { Name = "outra" }, "A", times: 6).Should().Be(5);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-03")]
    public void Release_abre_uma_vaga_e_sem_reserva_nao_faz_nada()
    {
        // Dado uma chave que nunca reservou, quando é devolvida, então ela não ganha tentativa a mais
        _limiter.Release(FiveInTenMinutes, "A");
        Reserve(FiveInTenMinutes, "A", times: 6).Should().Be(5);

        // Quando uma reserva é devolvida, então abre uma vaga só
        _limiter.Release(FiveInTenMinutes, "A");
        Reserve(FiveInTenMinutes, "A", times: 2).Should().Be(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-03")]
    public void Release_devolve_a_reserva_mais_nova()
    {
        // Dado 4 reservas às 12:00 e 1 às 12:05
        Reserve(FiveInTenMinutes, "A", times: 4).Should().Be(4);
        _time.SetUtcNow(Noon + TimeSpan.FromMinutes(5));
        Reserve(FiveInTenMinutes, "A", times: 1).Should().Be(1);

        // Quando uma é devolvida, então sai a das 12:05: às 12:10 não resta nenhuma
        _limiter.Release(FiveInTenMinutes, "A");
        _time.SetUtcNow(Noon + TimeSpan.FromMinutes(10));
        Reserve(FiveInTenMinutes, "A", times: 6).Should().Be(5);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-03")]
    public void A_chave_10_001_tira_a_primeira()
    {
        // Dado limite 1 e 10.001 chaves em sequência, sem o relógio andar
        var once = new AttemptRule("uma", 1, TimeSpan.FromMinutes(10));
        var other = once with { Name = "outra" };
        _limiter.TryReserve(other, Key(1)).Should().BeTrue();
        for (var i = 1; i <= MaxKeys + 1; i++)
        {
            _limiter.TryReserve(once, Key(i)).Should().BeTrue();
        }

        // Então a segunda continua recusada, e a primeira volta a passar
        _limiter.TryReserve(once, Key(2)).Should().BeFalse();
        _limiter.TryReserve(once, Key(1)).Should().BeTrue();

        // E a conta de chaves é de cada regra: a outra não perdeu nada
        _limiter.TryReserve(other, Key(1)).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-03")]
    public void Sai_a_chave_que_esta_ha_mais_tempo_sem_reservar_e_nao_a_mais_antiga()
    {
        // Dado limite 2, as chaves 1 e 2, nesta ordem, e a 1 reservando de novo
        var twice = new AttemptRule("duas", 2, TimeSpan.FromMinutes(10));
        Reserve(twice, Key(1), times: 1).Should().Be(1);
        Reserve(twice, Key(2), times: 2).Should().Be(2);
        Reserve(twice, Key(1), times: 1).Should().Be(1);

        // Quando outras chaves passam das 10.000
        for (var i = 3; i <= MaxKeys + 1; i++)
        {
            _limiter.TryReserve(twice, Key(i)).Should().BeTrue();
        }

        // Então quem saiu foi a 2, e a 1 continua no limite
        _limiter.TryReserve(twice, Key(1)).Should().BeFalse();
        _limiter.TryReserve(twice, Key(2)).Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-04")]
    public async Task Quinhentas_chamadas_ao_mesmo_tempo_na_mesma_chave_so_deixam_passar_cinco()
    {
        const int Callers = 500;
        const int Rounds = 20;
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado 500 chamadas que saem juntas, em 20 rodadas, uma chave por rodada
        var accepted = new int[Rounds];
        using var start = new Barrier(Callers);
        var callers = Enumerable.Range(0, Callers).Select(_ => Task.Factory.StartNew(
            () =>
            {
                try
                {
                    for (var round = 0; round < Rounds; round++)
                    {
                        start.SignalAndWait(cancellationToken);
                        if (_limiter.TryReserve(FiveInTenMinutes, Key(round)))
                        {
                            Interlocked.Increment(ref accepted[round]);
                        }
                    }
                }
                finally
                {
                    // Quem falhou sai da largada, para as outras chamadas não esperarem por ele para sempre
                    start.RemoveParticipant();
                }
            },
            cancellationToken,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default));
        await Task.WhenAll(callers).WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        // Então em cada rodada passam exatamente 5
        accepted.Should().AllBeEquivalentTo(5);
    }

    private int Reserve(AttemptRule rule, string key, int times) =>
        Enumerable.Range(0, times).Count(_ => _limiter.TryReserve(rule, key));

    private static string Key(int number) => number.ToString(CultureInfo.InvariantCulture);
}
