namespace Juker.Infrastructure.Telemetry;

/// <summary>Uma leitura completa da situação, com os avisos que ela gerar (SPEC-0008).</summary>
public interface IAlertMonitor
{
    /// <summary>O laço a chama a cada 30 s; os testes, direto. Uma por vez: a segunda espera.</summary>
    Task CheckAsync(CancellationToken cancellationToken);
}
