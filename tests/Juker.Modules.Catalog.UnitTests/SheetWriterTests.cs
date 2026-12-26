using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SheetWriterTests
{
    private const string Header = "titulo;artista;tipo;youtube;duracao;casa";

    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 1_000;

    private const string FormulaStart = "=+-@";
    private static readonly string[] Symbols = [";", "\"", "=", "+", "-", "@", "'", " ", "\n", "\r", "🎵", "👩‍🎤", ",", "("];

    [Fact]
    [Trait("Spec", "SPEC-0016:UT-04")]
    public void Import_catalog_le_o_mesmo_titulo_e_o_mesmo_canal()
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);

        Sheets.Array[Cases].Sample(
            sheets =>
            {
                foreach (var videos in sheets)
                {
                    // Quando a planilha é escrita e lida pelo leitor do import-catalog
                    var text = Write(videos);
                    var songs = Read(text);

                    // Então cada vídeo é uma linha, com o mesmo título e o mesmo canal
                    Lines(text).Should().HaveCount(videos.Length + 1);
                    songs.Select(song => (song.Title, song.Artist)).Should().Equal(
                        videos.Select(video => (OnOneLine(video.Title), OnOneLine(video.Channel))));
                    songs.Select(song => (song.VideoId, song.Duration)).Should().Equal(
                        videos.Select(video => (video.Id, video.Duration!.Value)));

                    foreach (var written in videos.SelectMany(video => new[] { video.Title, video.Channel }))
                    {
                        Count(seen, written);
                    }
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: sheets => $"{sheets.Length} planilhas");

        // E os textos passaram por tudo o que a planilha pode estragar
        seen.Should().HaveCount(5);
        seen.Values.Should().AllSatisfy(count => count.Should().BeGreaterThan(Cases / 10));
    }

    [Theory]
    [InlineData("=HYPERLINK(1)", "'=HYPERLINK(1)")]
    [InlineData("+55 Onze", "'+55 Onze")]
    [InlineData("-Menos-", "'-Menos-")]
    [InlineData("@canal", "'@canal")]
    [InlineData("'Til Tarde", "''Til Tarde")]
    [InlineData("  =1+1  ", "'=1+1")]
    [InlineData("\n=1+1", "'=1+1")]
    [InlineData("\t=1+1", "'=1+1")]
    [InlineData("\uFFFD=1+1", "'=1+1")]
    [InlineData("Um\nDois\uFFFDTrês", "Um Dois Três")]
    [InlineData("  Boate Azul ", "Boate Azul")]
    [InlineData("1=1 + 'a' - @b", "1=1 + 'a' - @b")]
    [Trait("Spec", "SPEC-0016:UT-04")]
    public void Titulo_e_canal_saem_como_texto_numa_linha_so(string original, string cell) =>
        Lines(Write([Video(0, original, original, 278)])).Should().Equal(
            Header,
            $"{cell};{cell};clipe;https://youtu.be/video000000;4:38;");

    // O import-catalog recusa o arquivo inteiro por um caractere nulo. O que sai no lugar do caractere é livre.
    [Theory]
    [InlineData("Boate\0Azul")]
    [InlineData("\0Boate Azul\0")]
    [InlineData("Boate\u0001\u001bAzul")]
    [Trait("Spec", "SPEC-0016:UT-04")]
    public void Caractere_de_controle_no_titulo_ou_no_canal_nao_trava_a_planilha(string text)
    {
        var songs = Read(Write([Video(0, text, "Canal", 278), Video(1, "Música", text, 278)]));

        songs.Should().HaveCount(2);
        songs[0].Title.Should().Contain("Boate").And.Contain("Azul");
        songs[1].Artist.Should().Contain("Boate").And.Contain("Azul");
    }

    [Theory]
    [InlineData(MediaKind.Clip, false, "clipe;https://youtu.be/video000000;4:38;")]
    [InlineData(MediaKind.Karaoke, true, "karaoke;https://youtu.be/video000000;4:38;sim")]
    [InlineData(MediaKind.Lyric, false, "letra;https://youtu.be/video000000;4:38;")]
    [InlineData(MediaKind.Live, true, "ao-vivo;https://youtu.be/video000000;4:38;sim")]
    [InlineData(MediaKind.Other, false, "outro;https://youtu.be/video000000;4:38;")]
    [Trait("Spec", "SPEC-0016:UT-04")]
    public void Tipo_e_casa_sao_os_que_a_pessoa_escolheu(MediaKind kind, bool house, string expected) =>
        Lines(Write([Video(0, "Música", "Canal", 278)], kind, house)).Should().Equal(Header, $"Música;Canal;{expected}");

    [Fact]
    [Trait("Spec", "SPEC-0016:UT-04")]
    public void Sem_videos_sai_so_o_cabecalho_com_BOM()
    {
        var text = Write([]);

        text.Should().StartWith("\uFEFF" + Header);
        Lines(text).Should().Equal(Header);
    }

    private static Gen<string> Letter { get; } =
        Gen.OneOf(Gen.Char['a', 'z'], Gen.Char['A', 'Z'], Gen.Char["áãçéôúÇÉ"]).Select(letter => letter.ToString());

    // Pelo menos uma letra, em qualquer lugar, e até 100 caracteres. "\r\n" fica de fora: a spec não diz se vira um espaço ou dois.
    private static Gen<string> Text { get; } =
        from before in Piece().Array[0, 9]
        from letter in Letter
        from after in Piece().Array[0, 9]
        let text = string.Concat([.. before, letter, .. after])
        where !text.Contains("\r\n", StringComparison.Ordinal)
        select text;

    private static Gen<ListedVideo[]> Sheets { get; } =
        (from title in Text
         from channel in Text
         from seconds in Gen.Int[1, 600]
         select (title, channel, seconds)).Array[1, 20]
        .Select(songs => songs.Select((song, index) => Video(index, song.title, song.channel, song.seconds)).ToArray());

    private static Gen<string> Piece() => Gen.Frequency((1, Letter), (1, Gen.OneOf(Symbols)));

    private static ListedVideo Video(int index, string title, string channel, int seconds) => new()
    {
        Id = $"video{index:D6}",
        Title = title,
        Channel = channel,
        Duration = TimeSpan.FromSeconds(seconds),
        IsEmbeddable = true,
    };

    private static string Write(ListedVideo[] videos, MediaKind kind = MediaKind.Clip, bool house = false)
    {
        using var writer = new StringWriter();
        SheetWriter.Write(writer, videos, kind, house);
        return writer.ToString();
    }

    private static IReadOnlyList<SheetSong> Read(string text)
    {
        using var reader = new StringReader(text);
        var sheet = SongSheet.Read(reader, hasVenue: false);
        sheet.IsSuccess.Should().BeTrue("a planilha tem de ser aceita, e o erro foi {0}", sheet.Error?.Message);
        sheet.Value.LineErrors.Should().BeEmpty();
        return sheet.Value.Songs;
    }

    private static string[] Lines(string text) =>
        text.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n');

    private static string OnOneLine(string text) => text.Replace('\n', ' ').Replace('\r', ' ').Trim();

    private static void Count(Dictionary<string, int> seen, string text)
    {
        var trimmed = text.Trim();
        Add("fórmula", FormulaStart.Contains(trimmed[0], StringComparison.Ordinal));
        Add("apóstrofo no começo", trimmed[0] == '\'');
        Add("aspas", text.Contains('"', StringComparison.Ordinal));
        Add("ponto e vírgula", text.Contains(';', StringComparison.Ordinal));
        Add("quebra de linha", trimmed.AsSpan().ContainsAny('\n', '\r'));

        void Add(string name, bool found)
        {
            if (found)
            {
                seen[name] = seen.GetValueOrDefault(name) + 1;
            }
        }
    }
}
