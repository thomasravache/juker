using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>Há quanto tempo a TV se calou e a música parou, sem ninguém precisar fazer conta (SPEC-0049, seção 3).</summary>
[Trait("Category", "Unit")]
public sealed class ElapsedTimeTests : AdminTestContext
{
    [Theory]
    [InlineData(1, "há 1 min")]
    [InlineData(59, "há 59 min")]
    [InlineData(60, "há 1 h")]
    [InlineData(119, "há 1 h")]
    [InlineData(1_439, "há 23 h")]
    [InlineData(1_440, "há mais de 1 dia")]
    [Trait("Spec", "SPEC-0049:UT-01")]
    public void Os_dois_textos_dizem_minutos_horas_ou_mais_de_um_dia(int minutes, string time)
    {
        var ago = TimeSpan.FromMinutes(minutes);

        var text = DrawFragment(Bar.Quiet.WithTv(Bar.TvOn with { Online = false, LastSeenAt = Bar.At - ago }).Paused(ago)).Text;

        text.Should().Contain($"TV sem sinal {time}. Confira a internet do bar e se o computador da TV está ligado.")
            .And.Contain($"Música pausada {time}.");
    }
}
