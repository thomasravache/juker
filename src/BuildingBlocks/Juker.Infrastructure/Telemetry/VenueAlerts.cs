#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0008): lança NotImplementedException até a implementação
using Juker.SharedKernel;

namespace Juker.Infrastructure.Telemetry;

/// <summary>Quando avisar sobre cada bar: guarda o que já foi avisado, sem banco e sem relógio (SPEC-0008).</summary>
public sealed class VenueAlerts
{
    /// <summary>Recebe a leitura de um bar e devolve os textos que ela gera, na ordem de envio.</summary>
    public IReadOnlyList<string> Read(VenueReading reading) => throw new NotImplementedException();

    /// <summary>Esquece, sem mensagem, os bares que não estão nesta lista.</summary>
    public void Keep(IReadOnlyCollection<VenueId> connected) => throw new NotImplementedException();
}
