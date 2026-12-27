using System.Collections;
using Juker.Infrastructure;

namespace Juker.Host.Alerts;

/// <summary>A requisição e o bar em cada linha do log. O bar é lido na hora de escrever, porque só se sabe qual é no meio.</summary>
internal sealed class RequestLogScope(string requestId, TenantScope tenant) : IEnumerable<KeyValuePair<string, object?>>
{
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        yield return KeyValuePair.Create<string, object?>("RequestId", requestId);
        if (tenant.VenueId is { } venue)
        {
            yield return KeyValuePair.Create<string, object?>("VenueId", venue.Value);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
