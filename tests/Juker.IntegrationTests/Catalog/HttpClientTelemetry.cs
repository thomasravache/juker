using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Tudo o que o <see cref="HttpClient"/> conta nas atividades e nas medidas das chamadas a esta porta.</summary>
internal sealed class HttpClientTelemetry : IDisposable
{
    private const string Source = "System.Net.Http";

    private readonly ConcurrentQueue<string> _activities = new();
    private readonly ConcurrentQueue<string> _measurements = new();
    private readonly ActivityListener _tracing;
    private readonly MeterListener _metrics = new();

    public HttpClientTelemetry(int port)
    {
        // Os outros testes rodam no mesmo processo: a porta do servidor falso separa as chamadas deste.
        var ours = new KeyValuePair<string, object?>("server.port", port);
        _tracing = new ActivityListener
        {
            ShouldListenTo = source => source.Name is Source,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.TagObjects.Contains(ours))
                {
                    _activities.Enqueue(Describe(activity));
                }
            },
        };
        ActivitySource.AddActivityListener(_tracing);

        _metrics.InstrumentPublished = static (instrument, listener) =>
        {
            if (instrument.Meter.Name is Source)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _metrics.SetMeasurementEventCallback<long>((instrument, _, tags, _) => Record(instrument, tags.ToArray()));
        _metrics.SetMeasurementEventCallback<double>((instrument, _, tags, _) => Record(instrument, tags.ToArray()));
        _metrics.Start();

        void Record(Instrument instrument, KeyValuePair<string, object?>[] tags)
        {
            if (tags.Contains(ours))
            {
                _measurements.Enqueue($"{instrument.Name} {Join(tags)}");
            }
        }
    }

    /// <summary>Uma linha por atividade, com o nome, as etiquetas e os eventos.</summary>
    public IReadOnlyList<string> Activities => [.. _activities];

    /// <summary>Uma linha por medida, com o nome e as etiquetas.</summary>
    public IReadOnlyList<string> Measurements => [.. _measurements];

    public void Dispose()
    {
        _tracing.Dispose();
        _metrics.Dispose();
    }

    private static string Describe(Activity activity) => string.Join(
        ' ',
        [
            activity.OperationName,
            activity.DisplayName,
            activity.StatusDescription,
            Join(activity.TagObjects),
            Join(activity.Baggage.Select(pair => KeyValuePair.Create(pair.Key, (object?)pair.Value))),
            .. activity.Events.Select(happened => $"{happened.Name} {Join(happened.Tags)}"),
        ]);

    private static string Join(IEnumerable<KeyValuePair<string, object?>> tags) => string.Join(' ', tags.Select(tag => $"{tag.Key}={tag.Value}"));
}
