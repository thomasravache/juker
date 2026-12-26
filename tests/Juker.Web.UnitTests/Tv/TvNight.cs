using System.Globalization;
using CsCheck;

namespace Juker.Web.UnitTests.Tv;

/// <summary>
/// Dez minutos gerados: o que o player faz com cada vídeo, quanto demora cada chamada e o que as pessoas mexem. O Juker está no
/// ar, sem pausa do bar nem problema, e sempre há o que tocar, que são as condições do INV-01.
/// </summary>
internal sealed record TvNight(TvSong[] Songs, (int Tenths, bool Late)[] Calls, (int Beat, TvTouch Touch)[] Touches)
{
    /// <summary>Os meios segundos de uma noite.</summary>
    public const int Beats = 10 * 60 * 2;

    private const int MaxSongs = 150;
    private const int MaxCalls = Beats / 4;

    private static readonly TvSong[] House = [new("casa 1"), new("casa 2") { NeverStarts = true }, new("casa 3") { RepeatsEnd = true }];

    private static readonly Gen<TvTouch> SomeTouch =
        Gen.OneOf(TvTouch.Skip, TvTouch.RemotePause, TvTouch.RemotePause, TvTouch.RemotePlay);

    /// <summary>
    /// Em metade das noites quase todo vídeo tem defeito; em um terço, toda chamada demora. Um pedido em cada quatro é do mesmo
    /// vídeo do anterior.
    /// </summary>
    public static Gen<TvNight> Any { get; } =
        from failing in Gen.Bool
        from slow in Gen.Int[0, 2].Select(third => third == 0)
        from songs in SongOf(failing).Array[MaxSongs]
        from repeats in Gen.Int[0, 3].Select(quarter => quarter == 0).Array[MaxSongs]
        from calls in Gen.Select(slow ? Gen.Int[40, 49] : Gen.Int[0, 49], Gen.Bool).Array[MaxCalls]
        from touches in Gen.Select(Gen.Int[0, Beats - 1], SomeTouch).Array[0, 15]
        select new TvNight(Named(songs, repeats), calls, [.. touches.OrderBy(touch => touch.Item1)]);

    public TvStage Open(TvCore core)
    {
        var next = 0;
        return new TvStage(new TvBar(Songs).WithHouse(House), core)
        {
            NextCall = () =>
            {
                var (tenths, late) = Calls[next++ % MaxCalls];
                return (tenths / 10.0, late);
            },
        };
    }

    public override string ToString()
    {
        var touches = string.Join(", ", Touches.Select(touch => $"{TvStage.Clock(touch.Beat / 2.0)} {touch.Touch}"));
        return $"músicas {string.Join("; ", Songs.Take(30).Select(Describe))}; mexeram em {touches}";
    }

    private static TvSong[] Named(TvSong[] songs, bool[] repeats)
    {
        var named = new TvSong[songs.Length];
        for (var index = 0; index < songs.Length; index++)
        {
            var title = $"{index + 1}";
            named[index] = index > 0 && repeats[index]
                ? named[index - 1] with { Title = title }
                : songs[index] with { Title = title, VideoId = $"video-{title}" };
        }

        return named;
    }

    private static Gen<TvSong> SongOf(bool failing) =>
        from seconds in Gen.Int[8, 200]
        from ad in Gen.Frequency((3, Gen.Const(0)), (1, Gen.Int[1, 55]))
        from loads in Gen.OneOf(1, 2, 3, TvSong.Always)
        from stop in Gen.Int[0, 160].Select(halves => halves / 2.0)
        from defect in Gen.Frequency(
            (failing ? 1 : 8, Gen.Const(new TvSong(""))),
            (failing ? 3 : 1, Gen.Const(new TvSong("") { Error = "unavailable" })),
            (1, Gen.Const(new TvSong("") { Error = "broken", ErrorLoads = 1 })),
            (1, Gen.Const(new TvSong("") { Error = "broken" })),
            (failing ? 3 : 1, Gen.Const(new TvSong("") { NeverStarts = true })),
            (failing ? 2 : 1, Gen.Const(new TvSong("") { StallsAt = stop, StallLoads = loads })))
        from repeatsEnd in Gen.Bool
        from repeatsPosition in Gen.Bool
        select defect with { Seconds = seconds, AdSeconds = ad, RepeatsEnd = repeatsEnd, RepeatsPosition = repeatsPosition };

    private static string Describe(TvSong song)
    {
        var defect = song switch
        {
            { NeverStarts: true } => "não começa",
            { Error: { } error } => $"{error} em {song.ErrorLoads} cargas",
            { StallsAt: { } stop } => $"trava em {stop} em {song.StallLoads} cargas",
            _ => "normal",
        };
        var extras = $"{(song.AdSeconds > 0 ? $", propaganda de {song.AdSeconds} s" : "")}{(song.RepeatsEnd ? ", fim repetido" : "")}{(song.RepeatsPosition ? ", posição velha" : "")}";
        return string.Create(CultureInfo.InvariantCulture, $"{song.Title} ({song.VideoId}) de {song.Seconds} s {defect}{extras}");
    }
}
