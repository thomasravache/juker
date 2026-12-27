using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.YouTube;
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

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Intruso_legivel_nao_faz_a_resposta_servir()
    {
        // Dado uma pedida ilegível, duas que não vieram e um vídeo bom que ninguém pediu
        var answer = new CheckAnswer([CheckSongs.Video("intruso")], ["estragada"]);

        // Então das pedidas não se conclui nada, nem das que não vieram
        var group = SongCheck.Apply(Songs, answer, CheckSongs.Now);
        group.Songs.Should().BeEmpty();
        group.Count.Should().Be(CheckCount.Zero);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void So_um_intruso_ilegivel_nao_e_resposta_vazia()
    {
        var answer = new CheckAnswer([], ["intruso"]);

        answer.For(Songs.Select(song => song.ExternalId)).IsUsable.Should().BeFalse();
        var group = SongCheck.Apply(Songs, answer, CheckSongs.Now);
        group.Songs.Should().BeEmpty();
        group.Count.Should().Be(CheckCount.Zero);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Unica_legivel_que_mudou_durante_a_chamada_ainda_faz_a_resposta_servir()
    {
        // Quando a única legível é importada antes de a resposta ser gravada
        var group = SongCheck.Apply(
            Songs, new CheckAnswer([Longer], ["estragada"]), CheckSongs.Now, isCurrent: song => song.ExternalId is not "legivel");

        // Então ela fica com o que a planilha trouxe, e a que não veio sai do ar
        group.Songs.Should().ContainSingle().Which.Should().Be(Songs[2] with { Available = false, CheckedAt = CheckSongs.Now });
        group.Count.Should().Be(new CheckCount(Checked: 1, Left: 1, Returned: 0, Changed: 0));
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Codigo_que_veio_legivel_e_ilegivel_conta_como_ilegivel()
    {
        var answer = new CheckAnswer([Longer, CheckSongs.Video("sumida")], ["legivel"]);

        var ours = answer.For(["legivel", "sumida"]);
        ours.Videos.Select(video => video.Id).Should().Equal("sumida");
        ours.Unreadable.Should().Equal("legivel");
        SongCheck.Apply([Songs[0], Songs[2]], answer, CheckSongs.Now).Songs.Should().ContainSingle().Which.ExternalId.Should().Be("sumida");
    }

    [Theory]
    [InlineData("\"title\": \"Emoji partido \\ud83d\", \"channelTitle\": \"Canal\"", "true")]
    [InlineData("\"title\": \"Música\", \"channelTitle\": \"Emoji partido \\ud83d\"", "true")]
    [InlineData("\"title\": 1979, \"channelTitle\": \"Canal\"", "true")]
    [InlineData("\"title\": \"Música\", \"channelTitle\": \"Canal\"", "\"true\"")]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Item_que_o_leitor_recusa_e_ilegivel_e_nao_derruba_os_outros(string snippet, string embeddable)
    {
        var answer = YouTubeVideos.ReadCheck(Response(Item("\"antes\""), Item("\"estragada\"", snippet, embeddable), Item("\"depois\"")));

        answer.Should().NotBeNull();
        answer!.Videos.Select(video => video.Id).Should().Equal("antes", "depois");
        answer.Unreadable.Should().Equal("estragada");
    }

    [Theory]
    [InlineData("""{ "snippet": { "title": "Música", "channelTitle": "Canal" } }""")]
    [InlineData("""{ "id": 1979, "snippet": { "title": "Música", "channelTitle": "Canal" } }""")]
    [InlineData("""{ "id": { "videoId": "estragada" } }""")]
    [InlineData("\"estragada\"")]
    [InlineData("null")]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Item_sem_id_de_texto_e_falha_da_resposta_inteira(string item) =>
        YouTubeVideos.ReadCheck(Response(Item("\"antes\""), item)).Should().BeNull();

    private static string Response(params string[] items) =>
        $$"""{ "kind": "youtube#videoListResponse", "items": [{{string.Join(", ", items)}}] }""";

    // Os pedaços entram como JSON cru: o escritor de JSON não aceita escrever emoji partido.
    private static string Item(string id, string snippet = "\"title\": \"Música\", \"channelTitle\": \"Canal\"", string embeddable = "true") =>
        $$"""
        {
          "id": {{id}},
          "snippet": { {{snippet}}, "liveBroadcastContent": "none" },
          "contentDetails": { "duration": "PT4M", "contentRating": {} },
          "status": { "privacyStatus": "public", "embeddable": {{embeddable}}, "madeForKids": false }
        }
        """;
}
