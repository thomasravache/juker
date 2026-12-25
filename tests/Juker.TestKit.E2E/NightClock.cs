#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0031): lança NotImplementedException até a implementação
namespace Juker.TestKit.E2E;

/// <summary>Leva o relógio do servidor do E2E às próximas 20:00 de <c>America/Sao_Paulo</c> (SPEC-0031, seção 6).</summary>
internal static class NightClock
{
    /// <summary>Segundos de <paramref name="now"/> até as próximas 20:00 de São Paulo, arredondados para cima.</summary>
    public static int SecondsUntilNight(DateTimeOffset now) => throw new NotImplementedException();

    /// <summary>Adianta o relógio do servidor pelo que falta no <paramref name="machineClock"/>; se não falta nada, não chama.</summary>
    public static Task AdvanceToNightAsync(TestControlClient control, TimeProvider machineClock) => throw new NotImplementedException();
}
