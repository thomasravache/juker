using AwesomeAssertions;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A porcentagem e o tempo do resumo como a pessoa os lê (SPEC-0039, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class NightTextsTests
{
    [Theory]
    [InlineData(2, 3, "2 (67% das que entraram)")]
    [InlineData(1, 8, "1 (13% das que entraram)")]
    [InlineData(3, 3, "3 (100% das que entraram)")]
    [InlineData(0, 3, "0 (0% das que entraram)")]
    [InlineData(0, 0, "0")]
    [Trait("Spec", "SPEC-0039:UT-04")]
    public void A_parte_das_que_entraram_e_um_numero_inteiro(int requesting, int entered, string text) =>
        NightTexts.RequestingOf(requesting, entered).Should().Be(text);

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-04")]
    public void A_parte_das_que_entraram_nunca_passa_de_100_por_cento()
    {
        NightTexts.RequestingOf(3, 2).Should().Be("3 (100% das que entraram)");
        NightTexts.RequestingOf(1, 0).Should().Be("1");
    }

    [Theory]
    [InlineData(0, "Nenhum")]
    [InlineData(45, "45 s")]
    [InlineData(60, "1 min")]
    [InlineData(160.9, "2 min 40 s")]
    [InlineData(3_605, "1 h")]
    [InlineData(3_900, "1 h 5 min")]
    [Trait("Spec", "SPEC-0039:UT-04")]
    public void O_tempo_sai_sem_a_parte_zerada_e_com_a_sobra_cortada(double seconds, string text) =>
        NightTexts.TimeOf(TimeSpan.FromSeconds(seconds)).Should().Be(text);
}
