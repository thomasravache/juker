using Juker.SharedKernel;

namespace Juker.Infrastructure.Telemetry;

/// <summary>Quando avisar sobre cada bar: guarda o que já foi avisado, sem banco e sem relógio (SPEC-0008).</summary>
public sealed class VenueAlerts
{
    private readonly Dictionary<VenueId, VenueNight> _venues = [];

    /// <summary>Recebe a leitura de um bar e devolve os textos que ela gera, na ordem de envio.</summary>
    public IReadOnlyList<string> Read(VenueReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        if (!_venues.TryGetValue(reading.Venue, out var night))
        {
            night = new VenueNight(reading.At);
            _venues.Add(reading.Venue, night);
        }

        return night.Read(reading);
    }

    /// <summary>Esquece, sem mensagem, os bares que não estão nesta lista.</summary>
    public void Keep(IReadOnlyCollection<VenueId> connected)
    {
        ArgumentNullException.ThrowIfNull(connected);

        foreach (var gone in _venues.Keys.Except(connected).ToList())
        {
            _venues.Remove(gone);
        }
    }
}
