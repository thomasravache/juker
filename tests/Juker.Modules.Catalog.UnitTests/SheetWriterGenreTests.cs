using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>A coluna <c>genero</c> na planilha que o <c>youtube-csv</c> escreve (SPEC-0056, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0056:UT-03")]
public sealed class SheetWriterGenreTests
{
    // A planilha destes dois vídeos como ela sai hoje, antes da SPEC-0056.
    private const string Today =
        "\uFEFFtitulo;artista;tipo;youtube;duracao;casa\r\n"
        + "Tempo Perdido;Legião Urbana;clipe;https://youtu.be/tempoPerd1d;5:02;sim\r\n"
        + "\"Anna Júlia; ao vivo\";Los Hermanos;clipe;https://youtu.be/annaJulia01;3:35;sim\r\n";

    private static readonly ListedVideo[] Videos =
    [
        new() { Id = "tempoPerd1d", Title = "Tempo Perdido", Channel = "Legião Urbana", Duration = new TimeSpan(0, 5, 2), IsEmbeddable = true },
        new() { Id = "annaJulia01", Title = "Anna Júlia; ao vivo", Channel = "Los Hermanos", Duration = new TimeSpan(0, 3, 35), IsEmbeddable = true },
    ];

    [Fact]
    public void Sem_genero_o_texto_e_o_de_hoje_e_com_ele_toda_linha_ganha_o_mesmo_valor_no_fim()
    {
        // Dado que, sem gênero, a planilha é idêntica à de hoje
        Write(Genres.None).Should().Be(Today);

        // Quando ela é escrita com Rock e Pop, então só há mais uma coluna, a última, igual nas duas linhas
        Write(Genres.Pop | Genres.Rock).Should().Be(
            "\uFEFFtitulo;artista;tipo;youtube;duracao;casa;genero\r\n"
            + "Tempo Perdido;Legião Urbana;clipe;https://youtu.be/tempoPerd1d;5:02;sim;rock,pop\r\n"
            + "\"Anna Júlia; ao vivo\";Los Hermanos;clipe;https://youtu.be/annaJulia01;3:35;sim;rock,pop\r\n");
    }

    [Fact]
    public void Import_catalog_le_de_volta_os_generos_de_cada_musica()
    {
        var sheet = SongSheet.Read(new StringReader(Write(Genres.BluesJazz | Genres.Electronic)), hasVenue: true);

        sheet.Error.Should().BeNull();
        sheet.Value.LineErrors.Should().BeEmpty();
        sheet.Value.HasGenres.Should().BeTrue();
        sheet.Value.Songs.Select(song => (song.Title, song.Genres)).Should().Equal(
            ("Tempo Perdido", Genres.Electronic | Genres.BluesJazz),
            ("Anna Júlia; ao vivo", Genres.Electronic | Genres.BluesJazz));
    }

    private static string Write(Genres genres)
    {
        using var writer = new StringWriter();
        SheetWriter.Write(writer, Videos, MediaKind.Clip, house: true, genres);
        return writer.ToString();
    }
}
