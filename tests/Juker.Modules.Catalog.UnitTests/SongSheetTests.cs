using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SongSheetTests
{
    private const string Header = "titulo;artista;tipo;youtube;duracao;casa";

    private const string TooBig = "O arquivo passa do limite de 5.000 músicas ou 5 MB.";
    private const string NotUtf8 = "O arquivo não está em UTF-8. Salve a planilha como CSV UTF-8.";
    private const string WrongHeader = "A primeira linha precisa ser esta: titulo;artista;tipo;youtube;duracao;casa";
    private const string NoSongs = "O arquivo não tem nenhuma música.";

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-01")]
    public void Planilha_salva_de_outro_jeito_da_as_mesmas_musicas_na_ordem()
    {
        // Dado o exemplo com BOM, \r\n, maiúsculas, zero na frente e linhas vazias no meio
        var text = "\uFEFF" + string.Join(
            "\r\n",
            "TITULO;ARTISTA;TIPO;YOUTUBE;DURACAO;CASA",
            "Evidências;Chitãozinho & Xororó;clipe;https://www.youtube.com/watch?v=abcDEF123_-;04:38;SIM",
            "",
            "Evidências (Karaokê);Canal do Karaokê;Karaokê;kar4OKEvid0;4:41;",
            ";;;;;",
            "\"Doce Menina; ao vivo\";\"Trio \"\"Boa Praça\"\"\";ao-vivo;https://youtu.be/doceMenina1;5:56;sim",
            "Back In Black;AC/DC;clipe;backINblack;4:15;",
            "Tempo Perdido;Legião Urbana;letra;https://www.youtube.com/shorts/tempoPerd1d;5:02;sim",
            "");

        // Quando ele é lido, então saem as cinco músicas
        ReadSongs(text).Should().Equal(
            new SheetSong("Evidências", "Chitãozinho & Xororó", MediaKind.Clip, "abcDEF123_-", new TimeSpan(0, 4, 38), House: true),
            new SheetSong("Evidências (Karaokê)", "Canal do Karaokê", MediaKind.Karaoke, "kar4OKEvid0", new TimeSpan(0, 4, 41), House: false),
            new SheetSong("Doce Menina; ao vivo", "Trio \"Boa Praça\"", MediaKind.Live, "doceMenina1", new TimeSpan(0, 5, 56), House: true),
            new SheetSong("Back In Black", "AC/DC", MediaKind.Clip, "backINblack", new TimeSpan(0, 4, 15), House: false),
            new SheetSong("Tempo Perdido", "Legião Urbana", MediaKind.Lyric, "tempoPerd1d", new TimeSpan(0, 5, 2), House: true));
    }

    [Theory]
    [InlineData("'=Soma", "=Soma")]
    [InlineData("'+Soma", "+Soma")]
    [InlineData("'-Soma", "-Soma")]
    [InlineData("'@Soma", "@Soma")]
    [InlineData("''Til I Collapse", "'Til I Collapse")]
    [InlineData("'Til I Collapse", "'Til I Collapse")]
    [InlineData("Bolero \"Ao Vivo\"", "Bolero \"Ao Vivo\"")]
    [InlineData("  Boate Azul ", "Boate Azul")]
    [Trait("Spec", "SPEC-0015:UT-01")]
    public void Titulo_e_artista_saem_sem_a_protecao_da_planilha_e_sem_espaco_nas_pontas(string written, string expected)
    {
        var song = ReadSongs(Sheet($"{written};{written};clipe;abcDEF123_-;4:38;")).Should().ContainSingle().Subject;

        song.Title.Should().Be(expected);
        song.Artist.Should().Be(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-01")]
    public void Espaco_nas_pontas_maiuscula_e_acento_nao_mudam_cabecalho_tipo_nem_casa()
    {
        var songs = ReadSongs(string.Join(
            '\n',
            " Título ;Artista;TIPO; YouTube;Duração;Casa ",
            "Um;A; CLIPE ; backINblack ; 3:00 ; Sim ",
            "Dois;A;KARAOKÊ;BACKinBLACK;3:00;",
            "Três;A;Letra;aaaaaaaaaa3;3:00; ",
            "Quatro;A;Ao-Vivo;aaaaaaaaaa4;3:00;SIM",
            "Cinco;A;Outro;aaaaaaaaaa5;3:00;"));

        songs.Select(song => (song.Kind, song.House)).Should().Equal(
            (MediaKind.Clip, true),
            (MediaKind.Karaoke, false),
            (MediaKind.Lyric, false),
            (MediaKind.Live, true),
            (MediaKind.Other, false));

        // E códigos que só diferem na maiúscula são vídeos diferentes
        songs.Take(2).Select(song => song.VideoId).Should().Equal("backINblack", "BACKinBLACK");
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-02")]
    public void Cada_linha_errada_mostra_so_o_primeiro_erro_com_o_numero_dela_no_arquivo()
    {
        var long201 = new string('a', 201);

        LineErrors(
            "Certa;Artista;clipe;aaaaaaaaa02;3:00;",
            "Repetida;Artista;clipe;abcDEF123_-;3:00;",
            "",
            "\"Sem fim;Artista;clipe;aaaaaaaaa05;3:00;",
            "Título;Artista;clipe;aaaaaaaaa06;3:00",
            "Título;Artista;clipe;aaaaaaaaa07;3:00;;",
            " ;Artista;clipe;aaaaaaaaa08;3:00;",
            $"{long201};Artista;clipe;aaaaaaaaa09;3:00;",
            "Título;;clipe;aaaaaaaaa10;3:00;",
            $"Título;{long201};clipe;aaaaaaaaa11;3:00;",
            "Título;Artista;show;aaaaaaaaa12;3:00;",
            "Título;Artista;;aaaaaaaaa13;3:00;",
            "Título;Artista;clipe;https://vimeo.com/1;3:00;",
            "Título;Artista;clipe;;3:00;",
            "Título;Artista;clipe;aaaaaaaaa16;4:75;",
            "Título;Artista;clipe;aaaaaaaaa17;3:00;x",
            "Título;Artista;clipe;https://youtu.be/abcDEF123_-;3:00;",
            "Título;Artista;show;aaaaaaaaa19;4:75;",
            ";;show;x;4:75;x",
            "Título;\"Artista;clipe;aaaaaaaaa21;3:00;").Should().Equal(
            "Linha 5: aspas sem fechar.",
            "Linha 6: são 6 colunas, e esta tem 5.",
            "Linha 7: são 6 colunas, e esta tem 7.",
            "Linha 8: falta o título.",
            "Linha 9: título com mais de 200 letras.",
            "Linha 10: falta o artista.",
            "Linha 11: artista com mais de 200 letras.",
            "Linha 12: tipo inválido. Use clipe, karaoke, letra, ao-vivo ou outro.",
            "Linha 13: tipo inválido. Use clipe, karaoke, letra, ao-vivo ou outro.",
            "Linha 14: vídeo do YouTube inválido.",
            "Linha 15: vídeo do YouTube inválido.",
            "Linha 16: duração inválida.",
            "Linha 17: a coluna casa aceita só sim ou vazio.",
            "Linha 18: vídeo repetido, já está na linha 3.",
            "Linha 19: tipo inválido. Use clipe, karaoke, letra, ao-vivo ou outro.",
            "Linha 20: falta o título.",
            "Linha 21: aspas sem fechar.",
            "Nada foi importado: 17 linhas com erro.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-02")]
    public void Aspas_sem_fechar_aparecem_mesmo_depois_de_outras_aspas_na_linha()
    {
        // Aspas no meio de um campo e texto depois das que fecharam não são erro, e não escondem as que ficaram abertas
        LineErrors(
            "Bolero \"Ao Vivo\";\"Artista;clipe;aaaaaaaaaa2;3:00;",
            "\"Bolero\" ao vivo;\"O \"\"Artista;clipe;aaaaaaaaaa3;3:00;",
            "Bolero \"Ao Vivo\";\"Artista\";clipe;aaaaaaaaaa4;3:00;\"\"").Should().Equal(
            "Linha 2: aspas sem fechar.",
            "Linha 3: aspas sem fechar.",
            "Nada foi importado: 2 linhas com erro.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-02")]
    public void Duracao_vai_de_um_segundo_em_diante_com_minutos_e_segundos_ate_59()
    {
        string[] wrong = ["4:75", "0:00", "60:00", "4:5", "4", "-1:00", "", "1:60:00"];
        LineErrors([.. wrong.Select((duration, i) => $"Título;Artista;clipe;aaaaaaaaaa{i};{duration};")]).Should().Equal(
            [.. wrong.Select((_, i) => $"Linha {i + 2}: duração inválida."), "Nada foi importado: 8 linhas com erro."]);

        ReadSongs(Sheet(
            "Título;Artista;clipe;aaaaaaaaaa1;0:01;",
            "Título;Artista;clipe;aaaaaaaaaa2;59:59;",
            "Título;Artista;clipe;aaaaaaaaaa3;1:02:03;",
            "Título;Artista;clipe;aaaaaaaaaa4;01:02:03;"))
            .Select(song => song.Duration)
            .Should().Equal(new TimeSpan(0, 0, 1), new TimeSpan(0, 59, 59), new TimeSpan(1, 2, 3), new TimeSpan(1, 2, 3));
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-02")]
    public void Titulo_e_artista_de_200_letras_passam()
    {
        var long200 = new string('ã', 200);

        var song = ReadSongs(Sheet($"{long200};{long200};clipe;abcDEF123_-;4:38;")).Should().ContainSingle().Subject;

        song.Title.Should().Be(long200);
        song.Artist.Should().Be(long200);
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-02")]
    public void Saem_as_vinte_primeiras_linhas_com_erro_e_o_total()
    {
        // Com 27, as 20 primeiras; com 20, todas; com uma, o singular
        LineErrors([.. Enumerable.Repeat("a", 27)]).Should().Equal(
            [.. Enumerable.Range(2, 20).Select(OneColumn), "Nada foi importado: 27 linhas com erro."]);
        LineErrors([.. Enumerable.Repeat("a", 20)]).Should().Equal(
            [.. Enumerable.Range(2, 20).Select(OneColumn), "Nada foi importado: 20 linhas com erro."]);
        LineErrors("a").Should().Equal(OneColumn(2), "Nada foi importado: 1 linha com erro.");

        static string OneColumn(int line) => $"Linha {line}: são 6 colunas, e esta tem 1.";
    }

    [Theory]
    [InlineData("", WrongHeader)]
    [InlineData("titulo,artista", WrongHeader)]
    [InlineData("\n" + Header + "\nTítulo;Artista;clipe;abcDEF123_-;4:38;", WrongHeader)]
    [InlineData("Título;Artista;clipe;abcDEF123_-;4:38;", WrongHeader)]
    [InlineData(Header, NoSongs)]
    [InlineData(Header + "\n\n;;;;;\n", NoSongs)]
    [InlineData(Header + "\nEvid\uFFFDncias;Artista;clipe;abcDEF123_-;4:38;", NotUtf8)]
    [InlineData("PK\u0003\u0004\uFFFD\uFFFD", NotUtf8)]
    [Trait("Spec", "SPEC-0015:UT-03")]
    public void Arquivo_recusado_devolve_so_o_texto_do_primeiro_erro_do_arquivo(string text, string expected) =>
        Refusal(text).Should().Be(expected);

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-03")]
    public void Caractere_nulo_nao_e_de_um_csv_em_utf8() =>
        Refusal(Sheet("T\0ítulo;Artista;clipe;abcDEF123_-;4:38;")).Should().Be(NotUtf8);

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-03")]
    public void Erro_do_arquivo_vem_antes_das_linhas_com_erro()
    {
        var text = Sheet("Certa;Artista;clipe;abcDEF123_-;4:38;sim", "Errada;Artista;show;x;4:75;");

        Refusal(text, hasVenue: false).Should().Be("A coluna casa precisa de --venue.");

        // Com --venue, a mesma planilha só tem a linha 3 errada
        var sheet = SongSheet.Read(new StringReader(text), hasVenue: true);
        sheet.Error.Should().BeNull();
        sheet.Value.LineErrors.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-03")]
    public void Passa_do_limite_com_mais_de_cinco_milhoes_de_caracteres_e_a_leitura_para_ali()
    {
        Refusal(new string('a', 5_000_001)).Should().Be(TooBig);
        Refusal(new string('a', 5_000_000)).Should().Be(WrongHeader);

        // E uma linha sem fim não é lida até o fim: só o limite e a folga de um bloco de leitura
        using var endless = new LongLine();
        SongSheet.Read(endless, hasVenue: true).Error!.Message.Should().Be(TooBig);
        endless.CharactersRead.Should().BeLessThan(6_000_000);
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-03")]
    public void Passa_do_limite_com_mais_de_cinco_mil_musicas()
    {
        string[] songs = [.. Enumerable.Range(1, 5_001).Select(number => $"Título;Artista;clipe;video{number:D6};3:00;")];

        Refusal(Sheet(songs)).Should().Be(TooBig);

        // Com 5.000 entram todas, e linha em branco não conta como música
        ReadSongs(Sheet([.. songs.Skip(1), "", ";;;;;"])).Should().HaveCount(5_000);
    }

    private static string Sheet(params string[] lines) => string.Join('\n', [Header, .. lines]);

    private static IReadOnlyList<SheetSong> ReadSongs(string text)
    {
        var sheet = SongSheet.Read(new StringReader(text), hasVenue: true);
        sheet.Error.Should().BeNull();
        sheet.Value.LineErrors.Should().BeEmpty();
        return sheet.Value.Songs;
    }

    private static IReadOnlyList<string> LineErrors(params string[] lines)
    {
        var sheet = SongSheet.Read(new StringReader(Sheet(lines)), hasVenue: true);
        sheet.Error.Should().BeNull("linha com erro não é erro do arquivo");
        return sheet.Value.LineErrors;
    }

    private static string Refusal(string text, bool hasVenue = true)
    {
        var sheet = SongSheet.Read(new StringReader(text), hasVenue);
        sheet.IsFailure.Should().BeTrue();
        return sheet.Error!.Message;
    }
}
