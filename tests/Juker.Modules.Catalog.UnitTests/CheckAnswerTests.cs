using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Quando a resposta com vídeos ilegíveis serve, e o que ela muda (SPEC-0038, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class CheckAnswerTests
{
    private static readonly ListedVideo Longer = CheckSongs.Video("legivel") with { Duration = TimeSpan.FromMinutes(5) };
    private static readonly CheckedSong[] Songs = [CheckSongs.Song("legivel"), CheckSongs.Song("estragada"), CheckSongs.Song("sumida")];

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Resposta_vazia_serve_e_tira_todas_do_ar()
    {
        var answer = new CheckAnswer([], []);

        answer.IsUsable.Should().BeTrue();
        var group = SongCheck.Apply(Songs, answer, CheckSongs.Now);
        group.Count.Should().Be(new CheckCount(Checked: 3, Left: 3, Returned: 0, Changed: 0));
        group.Songs.Should().HaveCount(3).And.OnlyContain(song => !song.Available && song.CheckedAt == CheckSongs.Now);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Toda_ilegivel_nao_serve_e_nao_muda_nem_a_que_nao_veio()
    {
        var answer = new CheckAnswer([], ["legivel", "estragada"]);

        answer.IsUsable.Should().BeFalse();
        var group = SongCheck.Apply(Songs, answer, CheckSongs.Now);
        group.Songs.Should().BeEmpty("nenhuma foi conferida");
        group.Count.Should().Be(CheckCount.Zero);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Uma_legivel_basta_e_so_a_ilegivel_fica_de_fora()
    {
        var answer = new CheckAnswer([Longer], ["estragada"]);

        answer.IsUsable.Should().BeTrue();
        var group = SongCheck.Apply(Songs, answer, CheckSongs.Now);
        group.Songs.Select(song => (song.ExternalId, song.Available, song.Duration)).Should().BeEquivalentTo(
        [
            ("legivel", true, TimeSpan.FromMinutes(5)), ("sumida", false, TimeSpan.FromMinutes(4)),
        ]);
        group.Count.Should().Be(new CheckCount(Checked: 2, Left: 1, Returned: 0, Changed: 1));
    }
}
