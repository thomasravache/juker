using Juker.SharedKernel;

namespace Juker.Infrastructure.Telemetry;

/// <summary>Os bares que têm uma TV conectada. Quem implementa é o módulo Playback.</summary>
public interface IConnectedVenues
{
    Task<IReadOnlyList<VenueId>> ListAsync(CancellationToken cancellationToken);
}
