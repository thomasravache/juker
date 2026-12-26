using AwesomeAssertions;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>Quanto falta para a próxima música da comanda, na tela Fila (SPEC-0024, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class ForecastTests : GuestTestContext
{
    public static TheoryData<TimeSpan, string> Forecasts => new()
    {
        { TimeSpan.Zero, "Deve tocar em cerca de 1 min." },
        { new TimeSpan(0, 1, 0), "Deve tocar em cerca de 1 min." },
        { new TimeSpan(0, 1, 1), "Deve tocar em cerca de 2 min." },
        { new TimeSpan(0, 7, 30), "Deve tocar em cerca de 8 min." },
        { new TimeSpan(0, 59, 0), "Deve tocar em cerca de 59 min." },
        { new TimeSpan(0, 59, 1), "Deve tocar em cerca de 1 h." },
        { new TimeSpan(1, 0, 0), "Deve tocar em cerca de 1 h." },
        { new TimeSpan(1, 0, 1), "Deve tocar em cerca de 1 h 10." },
        { new TimeSpan(1, 20, 0), "Deve tocar em cerca de 1 h 20." },
        { new TimeSpan(1, 30, 0), "Deve tocar em cerca de 1 h 30." },
        { new TimeSpan(1, 30, 1), GuestTexts.LongQueue },
    };

    [Theory]
    [MemberData(nameof(Forecasts))]
    [Trait("Spec", "SPEC-0024:UT-01")]
    public void A_previsao_arredonda_para_cima_e_acima_de_90_minutos_vira_fila_longa(TimeSpan ahead, string expected)
    {
        // Dado nada tocando e este tempo de música na frente do pedido da comanda
        var model = Night.Quiet.Waiting(Night.Request(12, "Evidências", device: Night.Mine));
        var waiting = model.Queue.Next.Select(item => item with { WaitAhead = ahead }).ToList();

        // Quando a fila é desenhada
        var screen = DrawFragment(model with { Queue = model.Queue with { Next = waiting } });

        // Então o texto é este, e só este
        ForecastsIn(screen).Should().Equal(expected);
    }

    // Uma música de 4 min com 1 min tocado faltam 3; a de 5 min que espera na frente completa 8.
    [Theory]
    [InlineData(60, "Deve tocar em cerca de 8 min.")]
    [InlineData(61, "Deve tocar em cerca de 8 min.")]
    [InlineData(59, "Deve tocar em cerca de 9 min.")]
    [InlineData(240, "Deve tocar em cerca de 5 min.")]
    [InlineData(400, "Deve tocar em cerca de 5 min.")]
    [Trait("Spec", "SPEC-0024:UT-01")]
    public void O_que_falta_da_que_toca_entra_na_conta_e_nunca_e_negativo(int positionInSeconds, string expected)
    {
        var model = Night.Quiet
            .Playing(Night.Request(7, "Boate Azul", minutes: 4), TimeSpan.FromSeconds(positionInSeconds))
            .Waiting(Night.Request(30, "Pense em Mim", minutes: 5), Night.Request(12, "Evidências", device: Night.Mine));

        ForecastsIn(DrawFragment(model)).Should().Equal(expected);
    }

    private static IEnumerable<string> ForecastsIn(GuestScreen screen) => screen.All("p, span, div")
        .Where(element => element.ChildElementCount == 0)
        .Select(GuestScreen.TextOf)
        .Where(text => text.StartsWith("Deve tocar", StringComparison.Ordinal) || text.StartsWith("A fila está longa", StringComparison.Ordinal));
}
