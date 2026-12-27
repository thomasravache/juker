using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Quais músicas entram na vez, em que ordem e em quantas chamadas (SPEC-0038, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class CheckTurnTests
{
    private static readonly DateTimeOffset Now = CheckSongs.Now;

    // Fora da ordem de propósito: quem põe em ordem é a regra.
    private static readonly CheckedSong[] Songs =
    [
        CheckSongs.Song("C", hoursAgo: 20) with { CheckedAt = Now.AddHours(-20).AddSeconds(-1) },
        CheckSongs.Song("E", hoursAgo: 25),
        CheckSongs.Song("B", hoursAgo: 20),
        CheckSongs.Song("D", hoursAgo: 25),
        CheckSongs.Song("A", hoursAgo: 1) with { Available = false },
    ];

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-01")]
    public void A_tarefa_leva_as_fora_do_ar_e_as_de_mais_de_20_horas() =>
        Codes(CheckTurn.Daily(Songs, Now)).Should().Equal("A", "D", "E", "C");

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-01")]
    public void O_comando_leva_todas_na_mesma_ordem() =>
        Codes(CheckTurn.Everything(Songs)).Should().Equal("A", "D", "E", "C", "B");

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-01")]
    public void Entre_as_fora_do_ar_tambem_vale_a_mais_antiga_e_no_empate_o_codigo()
    {
        CheckedSong[] songs =
        [
            CheckSongs.Song("toca", hoursAgo: 90),
            CheckSongs.Song("b-nova", hoursAgo: 2) with { Available = false },
            CheckSongs.Song("a-nova", hoursAgo: 2) with { Available = false },
            CheckSongs.Song("z-velha", hoursAgo: 30) with { Available = false },
        ];

        Codes(CheckTurn.Daily(songs, Now)).Should().Equal("z-velha", "a-nova", "b-nova", "toca");
        Codes(CheckTurn.Everything(songs)).Should().Equal("z-velha", "a-nova", "b-nova", "toca");
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-01")]
    public void Sem_musicas_nao_ha_chamada()
    {
        CheckTurn.Daily([], Now).Should().BeEmpty();
        CheckTurn.Daily([CheckSongs.Song("B", hoursAgo: 20)], Now).Should().BeEmpty();
        CheckTurn.Everything([]).Should().BeEmpty();
    }

    [Theory]
    [InlineData(50, new[] { 50 })]
    [InlineData(51, new[] { 50, 1 })]
    [Trait("Spec", "SPEC-0038:UT-01")]
    public void Cada_chamada_leva_ate_50(int songs, int[] calls)
    {
        CheckTurn.Daily(Many(songs), Now).Select(call => call.Count).Should().Equal(calls);
        CheckTurn.Everything(Many(songs)).Select(call => call.Count).Should().Equal(calls);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-01")]
    public void Com_10_050_musicas_saem_200_chamadas_e_as_que_sobraram_vem_primeiro_na_vez_seguinte()
    {
        // Dado 10.050 músicas conferidas há 25 horas
        var songs = Many(10_050);

        // Quando a vez é montada, então saem 200 chamadas de 50, sem repetir nenhuma, na tarefa e no comando
        var calls = CheckTurn.Daily(songs, Now);
        calls.Should().HaveCount(200).And.OnlyContain(call => call.Count == 50);
        var asked = Codes(calls).ToHashSet(StringComparer.Ordinal);
        asked.Should().HaveCount(10_000);
        Codes(CheckTurn.Everything(songs)).Should().Equal(Codes(calls));

        // E as 50 que sobraram abrem a vez do dia seguinte, que também para em 200
        var left = songs.Select(song => song.ExternalId).Where(code => !asked.Contains(code)).ToList();
        left.Should().HaveCount(50);
        CheckedSong[] checkedSongs = [.. songs.Select(song => asked.Contains(song.ExternalId) ? song with { CheckedAt = Now } : song)];
        var next = CheckTurn.Daily(checkedSongs, Now.AddDays(1));
        next.Should().HaveCount(200);
        next[0].Select(song => song.ExternalId).Should().BeEquivalentTo(left);
        CheckTurn.Everything(checkedSongs)[0].Select(song => song.ExternalId).Should().BeEquivalentTo(left);
    }

    private static CheckedSong[] Many(int count) => [.. Enumerable.Range(1, count).Select(number => CheckSongs.Song($"video{number:D6}", hoursAgo: 25))];

    private static IEnumerable<string> Codes(IReadOnlyList<IReadOnlyList<CheckedSong>> calls) =>
        calls.SelectMany(call => call).Select(song => song.ExternalId);
}
