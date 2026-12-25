#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0034): lança NotImplementedException até a implementação
namespace Juker.Infrastructure.Jobs;

/// <summary>O horário das tarefas diárias: 05:15 de <c>America/Sao_Paulo</c>.</summary>
public static class DailySchedule
{
    /// <summary>O primeiro 05:15 depois de <paramref name="now"/>; às 05:15 em ponto, o do dia seguinte.</summary>
    public static DateTimeOffset Next(DateTimeOffset now) => throw new NotImplementedException();
}
