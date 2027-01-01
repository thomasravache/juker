using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>A coluna <c>genero</c> da planilha, que pode faltar (SPEC-0056, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0056:UT-02")]
public sealed class SongSheetGenreTests
{
    private const string OldHeader = "titulo;artista;tipo;youtube;duracao;casa";
    private const string Header = OldHeader + ";genero";

    private const string WrongHeader = "A primeira linha precisa ser esta: titulo;artista;tipo;youtube;duracao;casa";
    private const string NoSongs = "O arquivo não tem nenhuma música.";

    private const string WrongGenre =
        "gênero inválido. Use rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel ou blues-jazz.";

    [Fact]
    public void Com_a_coluna_cada_musica_traz_os_generos_da_linha_dela()
    {
        // Dado a planilha com maiúscula, acento e espaço no cabeçalho e nos gêneros, e uma linha só com ; no meio
        var sheet = Read("\uFEFF" + string.Join(
            "\r\n",
            "Título;Artista;Tipo;YouTube;Duração;Casa; GÊNERO ",
            "Evidências;Chitãozinho & Xororó;clipe;https://youtu.be/abcDEF123_-;4:38;sim;sertanejo",
            "Tempo Perdido;Legião Urbana;letra;tempoPerd1d;5:02;; Rock , POP ",
            ";;;;;;",
            "Garçom;Reginaldo Rossi;ao-vivo;garcomVid01;4:20;;",
            "Xote Inventado;Trio Inventado;karaoke;xoteVideo01;3:10;sim;Forró",
            ""));

        // Quando ela é lida, então cada música tem os gêneros da linha, e a de célula vazia não tem nenhum
        sheet.LineErrors.Should().BeEmpty();
        sheet.Songs.Should().Equal(
            new SheetSong(
                "Evidências", "Chitãozinho & Xororó", MediaKind.Clip, "abcDEF123_-", new TimeSpan(0, 4, 38), House: true, Genres.Sertanejo),
            new SheetSong(
                "Tempo Perdido", "Legião Urbana", MediaKind.Lyric, "tempoPerd1d", new TimeSpan(0, 5, 2), House: false, Genres.Rock | Genres.Pop),
            new SheetSong("Garçom", "Reginaldo Rossi", MediaKind.Live, "garcomVid01", new TimeSpan(0, 4, 20), House: false, Genres.None),
            new SheetSong("Xote Inventado", "Trio Inventado", MediaKind.Karaoke, "xoteVideo01", new TimeSpan(0, 3, 10), House: true, Genres.Forro));
        sheet.HasGenres.Should().BeTrue();
    }

    [Fact]
    public void Planilha_sem_a_coluna_e_diferente_da_que_tem_as_celulas_vazias()
    {
        string[] songs = ["Garçom;Reginaldo Rossi;ao-vivo;garcomVid01;4:20;", "Tempo Perdido;Legião Urbana;letra;tempoPerd1d;5:02;sim"];

        // Dado a planilha antiga, em que nenhuma linha traz gênero e que diz que não tem a coluna
        var old = Read(string.Join('\n', [OldHeader, .. songs]));
        old.HasGenres.Should().BeFalse();
        old.Songs.Should().HaveCount(2).And.OnlyContain(song => song.Genres == Genres.None);

        // Quando ela ganha a coluna, com todas as células vazias, então as músicas são as mesmas, mas a planilha diz que a tem
        var empty = Read(Sheet([.. songs.Select(song => $"{song};")]));
        empty.Songs.Should().Equal(old.Songs);
        empty.HasGenres.Should().BeTrue();
    }

    [Fact]
    public void Linha_errada_diz_o_genero_invalido_ou_quantas_colunas_o_cabecalho_tem()
    {
        var sheet = Read(Sheet(
            "Seis campos;Artista;clipe;aaaaaaaaaa2;3:00;",
            "Errado;Artista;clipe;aaaaaaaaaa3;3:00;;roque",
            "Um certo e um errado;Artista;clipe;aaaaaaaaaa4;3:00;;rock,roque",
            "Nome da tela;Artista;clipe;aaaaaaaaaa5;3:00;;Samba e pagode",
            "Ponto e vírgula;Artista;clipe;aaaaaaaaaa6;3:00;;rock;pop",
            "Certa;Artista;clipe;aaaaaaaaaa7;3:00;;rock,pop"));

        sheet.LineErrors.Should().Equal(
            "Linha 2: são 7 colunas, e esta tem 6.",
            $"Linha 3: {WrongGenre}",
            $"Linha 4: {WrongGenre}",
            $"Linha 5: {WrongGenre}",
            "Linha 6: são 7 colunas, e esta tem 8.",
            "Nada foi importado: 5 linhas com erro.");
    }

    [Fact]
    public void Genero_e_o_ultimo_erro_conferido_antes_do_video_repetido()
    {
        var sheet = Read(Sheet(
            "Certa;Artista;clipe;aaaaaaaaaa2;3:00;;rock",
            "Casa e gênero;Artista;clipe;aaaaaaaaaa3;3:00;x;roque",
            "Gênero e repetido;Artista;clipe;aaaaaaaaaa2;3:00;;roque",
            "Só repetido;Artista;clipe;aaaaaaaaaa2;3:00;;pop"));

        sheet.LineErrors.Should().Equal(
            "Linha 3: a coluna casa aceita só sim ou vazio.",
            $"Linha 4: {WrongGenre}",
            "Linha 5: vídeo repetido, já está na linha 2.",
            "Nada foi importado: 3 linhas com erro.");
    }

    [Fact]
    public void So_os_dois_cabecalhos_valem()
    {
        // A coluna fora do lugar, com outro nome, sem nome ou com mais uma depois dela não é nenhum dos dois
        string[] wrong =
        [
            "titulo;artista;tipo;youtube;duracao;genero;casa", $"{OldHeader};generos", $"{OldHeader};", $"{Header};", $"{Header};genero",
        ];
        wrong.Should().AllSatisfy(header => Refusal($"{header}\nTítulo;Artista;clipe;abcDEF123_-;4:38;;").Should().Be(WrongHeader, "é {0}", header));

        // E os dois sem nenhuma música dão o erro de quem passou do cabeçalho
        Refusal(OldHeader).Should().Be(NoSongs);
        Refusal(Header).Should().Be(NoSongs);
    }

    private static string Sheet(params string[] lines) => string.Join('\n', [Header, .. lines]);

    private static SongSheet Read(string text)
    {
        var sheet = SongSheet.Read(new StringReader(text), hasVenue: true);
        sheet.Error.Should().BeNull("o arquivo tem de ser aceito; linha com erro não é erro do arquivo");
        return sheet.Value;
    }

    private static string Refusal(string text)
    {
        var sheet = SongSheet.Read(new StringReader(text), hasVenue: true);
        sheet.IsFailure.Should().BeTrue();
        return sheet.Error!.Message;
    }
}
