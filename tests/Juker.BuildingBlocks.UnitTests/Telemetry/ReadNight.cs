using CsCheck;
using Juker.Infrastructure.Telemetry;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>Até 200 leituras de 30 em 30 s de um bar, em trechos, com a virada das 06:00 no meio de boa parte delas.</summary>
/// <param name="HalfMinutesToCutoff">Quantas leituras faltam para a virada na primeira.</param>
/// <param name="QuietMinutes">Há quantos minutos foi a última batida antes da primeira leitura; nulo se a TV nunca falou.</param>
internal sealed record ReadNight(int HalfMinutesToCutoff, int? QuietMinutes, ReadStretch[] Stretches)
{
    private const int MaxReadings = 200;

    private static readonly DateTimeOffset Cutoff = BarNight.At("06:00:00");

    // Os trechos passam dos 2 e dos 5 minutos com folga, e os de uma leitura só também aparecem.
    private static readonly Gen<ReadStretch> Stretch =
        from count in Gen.Frequency((1, Gen.Int[1, 4]), (2, Gen.Int[5, 30]))
        from online in Gen.Frequency((3, Gen.Const(true)), (2, Gen.Const(false)))
        from paused in Gen.Frequency((5, Gen.Const(false)), (1, Gen.Const(true)))
        from accepting in Gen.Frequency((5, Gen.Const(true)), (1, Gen.Const(false)))
        from trouble in Gen.Frequency<VenueTrouble?>(
            (4, Gen.Const((VenueTrouble?)null)),
            (1, Gen.Const((VenueTrouble?)VenueTrouble.VideosFailing)),
            (1, Gen.Const((VenueTrouble?)VenueTrouble.NoSound)))
        from songAge in Gen.Frequency<int?>((6, Gen.Const((int?)0)), (2, Gen.Const((int?)null)), (1, Gen.Const((int?)1)))
        select new ReadStretch(count, online, paused, accepting, online ? trouble : null, songAge);

    public static Gen<ReadNight> Any { get; } =
        from toCutoff in Gen.Int[1, 2 * MaxReadings]
        from quiet in Gen.Frequency<int?>((1, Gen.Const((int?)null)), (3, Gen.Int[0, 90].Select(minutes => (int?)minutes)))
        from stretches in Stretch.Array[1, 40]
        select new ReadNight(toCutoff, quiet, stretches);

    public IEnumerable<VenueReading> Readings()
    {
        var at = Cutoff.AddSeconds(-30 * HalfMinutesToCutoff);
        DateTimeOffset? lastSeenAt = QuietMinutes is { } minutes ? at.AddMinutes(-minutes) : null;
        var left = MaxReadings;
        foreach (var stretch in Stretches)
        {
            DateOnly? songNight = stretch.SongAge is { } age ? BarNight.NightOf(at).AddDays(-age) : null;
            for (var index = 0; index < stretch.Count && left > 0; index++, left--)
            {
                lastSeenAt = stretch.Online ? at : lastSeenAt;
                yield return BarNight.Fine(at) with
                {
                    Online = stretch.Online,
                    LastSeenAt = lastSeenAt,
                    Paused = stretch.Paused,
                    AcceptingRequests = stretch.Accepting,
                    SongNight = songNight,
                    Trouble = stretch.Trouble,
                };
                at = at.AddSeconds(30);
            }
        }
    }

    public override string ToString() =>
        $"{HalfMinutesToCutoff} leituras antes da virada, última batida há {QuietMinutes} min: {string.Join("; ", Stretches.Select(stretch => stretch.ToString()))}";
}
