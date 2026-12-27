using System.Collections.Concurrent;
using Juker.Infrastructure.Telemetry;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Alerts;

/// <summary>A lista de verdade, com a hora de cada leitura anotada.</summary>
internal sealed class ObservedVenues(IConnectedVenues inner, TimeProvider time, ConcurrentQueue<DateTimeOffset> readings) : IConnectedVenues
{
    public Task<IReadOnlyList<VenueId>> ListAsync(CancellationToken cancellationToken)
    {
        readings.Enqueue(time.GetUtcNow());
        return inner.ListAsync(cancellationToken);
    }
}
