using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Sessions.Domain;
using Xunit;

namespace Juker.Modules.Sessions.UnitTests;

[Trait("Category", "Unit")]
public sealed class TvPinTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 1_000;

    private static readonly TimeSpan Quarter = TimeSpan.FromMinutes(15);
    private static readonly DateTimeOffset Noon = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    // Os 32 bytes de valor 0 a 31, do exemplo da spec.
    private static readonly byte[] ExampleSecret = [.. Enumerable.Range(0, 32).Select(value => (byte)value)];

    [Fact]
    [Trait("Spec", "SPEC-0013:UT-01")]
    public void O_exemplo_da_spec_da_o_mesmo_passe_e_o_mesmo_codigo()
    {
        // Quando o par é calculado às 12:00 UTC, então é o do comando em Python da seção 6
        TvPin.At(ExampleSecret, Noon).Should().Be(new VenuePin("3027", "Z01BwlS2egAvKlmRb_MxFg", Noon + Quarter));

        // E o fuso em que o instante está escrito não muda nada
        TvPin.At(ExampleSecret, Noon.ToOffset(TimeSpan.FromHours(-3)))
            .Should().Be(new VenuePin("3027", "Z01BwlS2egAvKlmRb_MxFg", Noon + Quarter));
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:UT-02")]
    public void O_par_muda_a_cada_quinze_minutos()
    {
        var first = TvPin.At(ExampleSecret, At(12, 0, 0));

        TvPin.At(ExampleSecret, At(12, 14, 59)).Should().Be(first);

        var next = TvPin.At(ExampleSecret, At(12, 15, 0));
        next.Pass.Should().NotBe(first.Pass);
        next.ExpiresAt.Should().BeExactly(At(12, 30, 0));
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:UT-02")]
    public void O_par_vale_na_janela_dele_e_na_seguinte()
    {
        // Dado o par das 12:00
        var pin = TvPin.At(ExampleSecret, At(12, 0, 0));

        // Então o passe não vale antes de aparecer nem depois de duas janelas
        AcceptsPass(At(11, 59, 59)).Should().BeFalse();
        AcceptsPass(At(12, 30, 0)).Should().BeFalse();

        // E os dois valem do começo de uma ao fim da outra
        foreach (var instant in new[] { At(12, 0, 0), At(12, 15, 0), At(12, 29, 59) })
        {
            AcceptsPass(instant).Should().BeTrue("às {0:T} o passe das 12:00 vale", instant);
            TvPin.AcceptsCode(ExampleSecret, instant, pin.Code).Should().BeTrue("às {0:T} o código das 12:00 vale", instant);
        }

        bool AcceptsPass(DateTimeOffset instant) => TvPin.AcceptsPass(ExampleSecret, instant, pin.Pass);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:UT-03")]
    public void Todo_par_tem_o_formato_do_contrato_e_vale_ate_quinze_minutos_depois_da_troca()
    {
        PinCases.Array[Cases].Sample(
            cases =>
            {
                foreach (var (secret, now) in cases)
                {
                    var because = $"segredo {Convert.ToHexString(secret)}, instante {now:O}";
                    var pin = TvPin.At(secret, now);

                    // Então o par tem o formato que a TV mostra e o QR Code leva
                    pin.Code.Should().MatchRegex(@"\A[0-9]{4}\z", because);
                    pin.Pass.Should().MatchRegex(@"\A[A-Za-z0-9_-]{22}\z", because);

                    // E a troca vem depois do instante, no máximo 15 minutos à frente
                    pin.ExpiresAt.Should().BeAfter(now, because).And.BeOnOrBefore(now + Quarter, because);

                    // E quem leu o par no último instante ainda tem 15 minutos
                    foreach (var instant in new[] { now, pin.ExpiresAt, pin.ExpiresAt + Quarter - TimeSpan.FromSeconds(1) })
                    {
                        TvPin.AcceptsCode(secret, instant, pin.Code).Should().BeTrue("código às {0:O}; {1}", instant, because);
                        TvPin.AcceptsPass(secret, instant, pin.Pass).Should().BeTrue("passe às {0:O}; {1}", instant, because);
                    }
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: cases => $"{cases.Length} casos");
    }

    private static Gen<(byte[] Secret, DateTimeOffset Now)> PinCases { get; } = Gen.Select(Gen.Byte.Array[32], Instants());

    // De 2020 a 2040: qualquer instante, ou um colado na troca, um tick antes, nela e um tick depois.
    private static Gen<DateTimeOffset> Instants()
    {
        var first = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var span = new DateTimeOffset(2041, 1, 1, 0, 0, 0, TimeSpan.Zero) - first;
        var anywhere = Gen.Long[0, span.Ticks - 1].Select(first.AddTicks);
        var atChange = Gen.Select(
            Gen.Long[1, (span.Ticks / Quarter.Ticks) - 1],
            Gen.Long[-1, 1],
            (window, ticks) => first.AddTicks((window * Quarter.Ticks) + ticks));
        return Gen.OneOf(anywhere, atChange);
    }

    private static DateTimeOffset At(int hour, int minute, int second) => new(2030, 1, 1, hour, minute, second, TimeSpan.Zero);
}
