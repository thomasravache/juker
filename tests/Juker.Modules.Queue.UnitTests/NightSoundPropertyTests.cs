using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>Silêncio é só tempo sem música, em 5.000 noites geradas (SPEC-0039, INV-01).</summary>
[Trait("Category", "Unit")]
public sealed class NightSoundPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Nights = 5_000;
    private const int MostSongs = 50;
    private const int Limit = 10_000;

    private static readonly DateTimeOffset Opening = new(2030, 1, 1, 19, 0, 0, TimeSpan.FromHours(-3));

    // O tempo entre uma música e a seguinte, em milissegundos: de 0 a 30 min, com muitos perto do limite.
    private static readonly Gen<int> Gap = Gen.OneOf(Gen.Const(Limit), Gen.Const(Limit + 1), Gen.Int[0, 2 * Limit], Gen.Int[0, 1_800_000]);

    private static readonly Gen<FinishReason> End = Gen.OneOf(
        Gen.Const(FinishReason.Played), Gen.Const(FinishReason.Skipped), Gen.Const(FinishReason.Failed));

    private static readonly Gen<PlayedSong[]> Night = Gen
        .Select(Gen.Select(Gap, Gen.Int[0, 600_000], End).Array[0, MostSongs], Gen.Bool)
        .Select((songs, lastPlays) => Line(songs, lastPlays));

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-02")]
    public void O_silencio_e_a_musica_cabem_na_noite_e_a_que_falhou_nao_muda_nada()
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["noite sem música"] = 0,
            ["noite de 50 músicas"] = 0,
            ["noite com silêncio"] = 0,
            ["noite com mais de um silêncio"] = 0,
            ["noite de várias músicas sem silêncio"] = 0,
            ["falha entre duas músicas"] = 0,
            ["última tocando"] = 0,
        };

        Night.Array[Nights].Sample(
            nights =>
            {
                // As mais curtas primeiro: se a regra quebra, a noite que aparece na falha é pequena
                foreach (var night in nights.OrderBy(night => night.Length))
                {
                    PlayedSong[] heard = [.. night.Where(song => song.Reason != FinishReason.Failed)];
                    var silence = NightSound.SilenceOf(night);
                    if (Problem(silence, heard) is { } problem)
                    {
                        Assert.Fail($"{problem}: {silence}. {Text(night)}");
                    }

                    See("noite sem música", night.Length == 0);
                    See("noite de 50 músicas", night.Length == MostSongs);
                    See("noite com silêncio", silence.Total > TimeSpan.Zero);
                    See("noite com mais de um silêncio", silence.Total > silence.Longest);
                    See("noite de várias músicas sem silêncio", heard.Length > 1 && silence.Total == TimeSpan.Zero);
                    See("falha entre duas músicas", night.Length > 2 && night.Skip(1).SkipLast(1).Any(song => song.Reason == FinishReason.Failed));
                    See("última tocando", night is [.., { FinishedAt: null }]);
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: nights => $"{nights.Length} noites");

        seen.Should().AllSatisfy(kind => kind.Value.Should().BePositive("a propriedade precisa passar por: {0}", kind.Key));

        void See(string kind, bool happened) => seen[kind] += happened ? 1 : 0;
    }

    private static string? Problem(Silence silence, PlayedSong[] heard)
    {
        if (silence.Longest < TimeSpan.Zero || silence.Longest > silence.Total)
        {
            return "O maior silêncio passa do total";
        }

        // Da que toca agora só se sabe o começo
        var night = heard is [var first, .., var last] ? EndOf(last) - first.StartedAt : TimeSpan.Zero;
        var music = heard.Length < 2 ? TimeSpan.Zero : heard.Aggregate(TimeSpan.Zero, (sum, song) => sum + (EndOf(song) - song.StartedAt));
        if (silence.Total + music > night)
        {
            return "O silêncio e a música passam do tamanho da noite";
        }

        return NightSound.SilenceOf(heard) == silence ? null : "Sem as que falharam, o silêncio é outro";
    }

    private static DateTimeOffset EndOf(PlayedSong song) => song.FinishedAt ?? song.StartedAt;

    // Uma depois da outra; só a última pode estar tocando.
    private static PlayedSong[] Line((int Gap, int Length, FinishReason End)[] songs, bool lastPlays)
    {
        var line = new PlayedSong[songs.Length];
        var clock = Opening;
        for (var index = 0; index < songs.Length; index++)
        {
            var (gap, length, end) = songs[index];
            var start = clock.AddMilliseconds(gap);
            clock = start.AddMilliseconds(length);
            line[index] = new PlayedSong(start, clock, end, TimeSpan.FromMinutes(4));
        }

        if (lastPlays && line.Length > 0)
        {
            line[^1] = line[^1] with { FinishedAt = null, Reason = null };
        }

        return line;
    }

    private static string Text(IEnumerable<PlayedSong> night) => string.Join(
        "; ",
        night.Select(song => string.Create(
            CultureInfo.InvariantCulture, $"{song.StartedAt:HH:mm:ss.fff} a {song.FinishedAt:HH:mm:ss.fff} {song.Reason}")));
}
