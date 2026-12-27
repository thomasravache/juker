using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SongCheckPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 500;

    // O que o fornecedor responde sobre cada música.
    private enum Answer
    {
        Good,
        Refused,
        Missing,
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-04")]
    public void Conferir_de_novo_com_a_mesma_resposta_nao_muda_nada()
    {
        var seen = new Coverage();

        // Dado grupos de músicas em qualquer situação, cada um com uma resposta
        Checks.Array[Cases].Sample(
            checks =>
            {
                foreach (var check in checks)
                {
                    ShouldSettle(check, seen);
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: checks => $"{checks.Length} conferências");

        // E os casos passaram pelo grupo vazio, por 60 músicas, por vídeo a mais e por todas as contas
        seen.Should().BeEquivalentTo(new Coverage { Empty = true, Full = true, Extra = true, Left = true, Returned = true, Changed = true, Stayed = true });
    }

    private static Gen<string> Texts { get; } = Gen.OneOf(
        Gen.Const("Música"), Gen.Const("Música (Ao Vivo)"), Gen.Const("Canal"), Gen.Const("Outro Canal"));

    private static Gen<(CheckedSong Song, ListedVideo? Video)> Pairs { get; } =
        from title in Texts
        from artist in Texts
        from hasLast in Gen.Bool
        from lastTitle in Texts
        from lastChannel in Texts
        from seconds in Gen.Int[1, 3]
        from available in Gen.Bool
        from failures in Gen.Int[0, 3]
        from hoursAgo in Gen.Int[0, 1_000]
        from answer in Gen.Frequency((5, Gen.Const(Answer.Good)), (2, Gen.Const(Answer.Refused)), (1, Gen.Const(Answer.Missing)))
        from newTitle in Texts
        from newChannel in Texts
        from newSeconds in Gen.Int[1, 3]
        select (
            CheckSongs.Song("", hoursAgo) with
            {
                Title = title,
                Artist = artist,
                Duration = TimeSpan.FromMinutes(seconds),
                Available = available,
                TvFailures = failures,
                LastTitle = hasLast ? lastTitle : null,
                LastChannel = hasLast ? lastChannel : null,
            },
            answer == Answer.Missing
                ? null
                : CheckSongs.Video("") with
                {
                    Title = newTitle,
                    Channel = newChannel,
                    Duration = TimeSpan.FromMinutes(newSeconds),
                    IsPrivate = answer == Answer.Refused,
                });

    private static Gen<Check> Checks { get; } =
        from pairs in Gen.OneOf(Pairs.Array[0, 60], Pairs.Array[60], Pairs.Array[0])
        from extra in Gen.Int[0, 2]
        select new Check(
            [.. pairs.Select((pair, index) => pair.Song with { ExternalId = $"video{index:D2}" })],
            [
                .. pairs.Select((pair, index) => pair.Video is null ? null : pair.Video with { Id = $"video{index:D2}" }).OfType<ListedVideo>(),
                .. Enumerable.Range(0, extra).Select(index => CheckSongs.Video($"intruso{index}")),
            ]);

    private static void ShouldSettle(Check check, Coverage seen)
    {
        var first = SongCheck.Apply(check.Songs, check.Answer, CheckSongs.Now);
        var second = SongCheck.Apply(first.Songs, check.Answer, CheckSongs.Now.AddHours(1));

        // A segunda vez conta as mesmas músicas, e só a hora da conferência muda
        second.Count.Should().Be(new CheckCount(check.Songs.Length, Left: 0, Returned: 0, Changed: 0));
        second.Songs.Should().BeEquivalentTo(first.Songs.Select(song => song with { CheckedAt = CheckSongs.Now.AddHours(1) }));
        first.Songs.Select(song => song.ExternalId).Should().BeEquivalentTo(check.Songs.Select(song => song.ExternalId));

        seen.Empty |= check.Songs.Length == 0;
        seen.Full |= check.Songs.Length == 60;
        seen.Extra |= check.Answer.Any(video => video.Id.StartsWith("intruso", StringComparison.Ordinal));
        seen.Left |= first.Count.Left > 0;
        seen.Returned |= first.Count.Returned > 0;
        seen.Changed |= first.Count.Changed > 0;
        seen.Stayed |= first.Songs.Any(song => !song.Available && song.TvFailures >= 2);
    }

    /// <param name="Songs">As músicas pedidas.</param>
    /// <param name="Answer">Os vídeos que vieram, com os que ninguém pediu.</param>
    private sealed record Check(CheckedSong[] Songs, ListedVideo[] Answer);

    private sealed record Coverage
    {
        public bool Empty { get; set; }

        public bool Full { get; set; }

        public bool Extra { get; set; }

        public bool Left { get; set; }

        public bool Returned { get; set; }

        public bool Changed { get; set; }

        /// <summary>Uma que falhou duas vezes na TV e continua fora.</summary>
        public bool Stayed { get; set; }
    }
}
