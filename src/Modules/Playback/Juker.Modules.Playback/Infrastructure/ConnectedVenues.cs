#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0008): lança NotImplementedException até a implementação
using Juker.Infrastructure.Telemetry;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Infrastructure;

/// <summary>Os bares com TV conectada, para os avisos (SPEC-0008).</summary>
internal sealed class ConnectedVenues : IConnectedVenues
{
    public Task<IReadOnlyList<VenueId>> ListAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
}
