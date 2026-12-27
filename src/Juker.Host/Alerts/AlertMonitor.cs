#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0008): lança NotImplementedException até a implementação
using Juker.Infrastructure.Telemetry;

namespace Juker.Host.Alerts;

/// <summary>Lê a situação dos bares e do servidor e manda os avisos (SPEC-0008).</summary>
internal sealed class AlertMonitor : IAlertMonitor
{
    public Task CheckAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
}
