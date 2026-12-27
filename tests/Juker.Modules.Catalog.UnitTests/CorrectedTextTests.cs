using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>O que uma pessoa corrigiu na planilha fica; o resto acompanha o YouTube (SPEC-0038, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class CorrectedTextTests
{
    private const string Id = "confereA001";
    private const string Shown = "Evidências";
    private const string Provided = "Evidências (Ao Vivo)";
    private const string Channel = "Ao Vivo";

    private static readonly DateTimeOffset Now = CheckSongs.Now;

    private static readonly CheckedSong Imported =
        CheckSongs.Song(Id) with { Title = Shown, Artist = Channel, LastTitle = null, LastChannel = null };

    private static readonly ListedVideo Video = CheckSongs.Video(Id) with { Title = Provided, Channel = Channel };

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-06")]
    public void Na_primeira_conferencia_o_titulo_diferente_e_correcao_e_o_artista_igual_acompanha()
    {
        // Quando o YouTube responde pela primeira vez, então nada do que se vê muda, e o que ele disse fica guardado
        var first = Check(Imported, Video);
        first.Song.Should().Be(Imported with { CheckedAt = Now, LastTitle = Provided, LastChannel = Channel });
        first.Changed.Should().Be(0);

        // E, quando o canal e o título mudam no YouTube, só o artista muda
        var second = Check(first.Song, Video with { Title = "Evidências (Remasterizado)", Channel = "Outro Canal" });
        (second.Song.Title, second.Song.Artist).Should().Be((Shown, "Outro Canal"));
        second.Changed.Should().Be(1);

        // E a correção continua valendo quando o YouTube repete a resposta ou muda outra vez
        var third = Check(second.Song, Video with { Title = "Evidências (HD)", Channel = "Outro Canal" });
        (third.Song.Title, third.Song.Artist).Should().Be((Shown, "Outro Canal"));
        third.Changed.Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-06")]
    public void Titulo_igual_ao_ultimo_passa_a_ser_o_novo()
    {
        var (song, changed) = Check(Imported with { LastTitle = Shown, LastChannel = Channel }, Video);

        (song.Title, song.Artist).Should().Be((Provided, Channel));
        changed.Should().Be(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-06")]
    public void Titulo_diferente_do_ultimo_foi_corrigido_e_fica()
    {
        var (song, changed) = Check(Imported with { LastTitle = "Evidências [Oficial]", LastChannel = Channel }, Video with { Channel = "Outro Canal" });

        (song.Title, song.Artist).Should().Be((Shown, "Outro Canal"));
        changed.Should().Be(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-06")]
    public void O_artista_corrigido_tambem_fica_e_o_titulo_segue_a_regra_dele()
    {
        var song = Imported with { Artist = "Chitãozinho & Xororó", LastTitle = Shown, LastChannel = Channel };

        var (after, _) = Check(song, Video with { Channel = "Outro Canal" });

        (after.Title, after.Artist).Should().Be((Provided, "Chitãozinho & Xororó"));
    }

    private static (CheckedSong Song, int Changed) Check(CheckedSong song, ListedVideo video)
    {
        var group = SongCheck.Apply([song], [video], Now);
        return (group.Songs.Should().ContainSingle().Subject, group.Count.Changed);
    }
}
