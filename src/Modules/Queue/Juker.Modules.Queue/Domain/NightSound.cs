using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Queue.Domain;

/// <summary>O silêncio e a música parada no meio de uma noite (SPEC-0039, seção 6).</summary>
public static class NightSound
{
    // O tempo normal de trocar de música: só conta o que passa dele, e conta inteiro.
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(10);

    /// <summary>O tempo sem música entre as que soaram.</summary>
    /// <param name="songs">As que começaram na noite, em ordem de começo.</param>
    public static Silence SilenceOf(IReadOnlyList<PlayedSong> songs)
    {
        ArgumentNullException.ThrowIfNull(songs);

        // A que falhou não soou: o tempo dela fica dentro do intervalo.
        var heard = songs.Where(song => song.Reason is null or FinishReason.Played or FinishReason.Skipped).ToList();
        var longest = TimeSpan.Zero;
        var total = TimeSpan.Zero;
        foreach (var (song, next) in heard.Zip(heard.Skip(1)))
        {
            if (next.StartedAt - song.FinishedAt is { } gap && gap > Tolerance)
            {
                longest = gap > longest ? gap : longest;
                total += gap;
            }
        }

        return new Silence(longest, total);
    }

    /// <summary>A soma do tempo a mais das que demoraram além da própria duração.</summary>
    /// <param name="songs">As que começaram na noite.</param>
    /// <param name="rules">As regras do bar, que dizem se a música acabou na noite em que começou.</param>
    public static TimeSpan StalledTimeOf(IReadOnlyList<PlayedSong> songs, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(songs);
        ArgumentNullException.ThrowIfNull(rules);

        var stalled = TimeSpan.Zero;
        foreach (var song in songs)
        {
            // A que só acabou em outra noite ficou no meio porque a TV foi desligada.
            if (song is { Reason: FinishReason.Played or FinishReason.Skipped, FinishedAt: { } finishedAt }
                && finishedAt - song.StartedAt - song.Duration is var extra && extra > Tolerance
                && rules.NightOf(finishedAt) == rules.NightOf(song.StartedAt))
            {
                stalled += extra;
            }
        }

        return stalled;
    }
}
