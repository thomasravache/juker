using System.IO.Compression;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class ImportRefusedTests(PostgresFixture db)
{
    private const string NotUtf8 = "O arquivo não está em UTF-8. Salve a planilha como CSV UTF-8.";
    private const string NewSong = "Boate Azul;Bruno & Marrone;clipe;boateAzul01;3:50;";

    [Fact]
    [Trait("Spec", "SPEC-0015:IT-03")]
    public async Task Arquivo_recusado_diz_o_motivo_e_nao_muda_catalogo_nem_playlist()
    {
        // Dado o exemplo no Bar do Rock. Uma hora depois, qualquer gravação apareceria no banco
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Example, "rock");
        factory.Time.Advance(TimeSpan.FromHours(1));
        var database = await factory.ReadDatabaseAsync();
        var playlist = await factory.GetPlaylistAsync(rock);
        playlist.Should().HaveCount(3);

        // Quando chega uma linha com erro, junto com uma música nova que está certa
        (await RefuseAsync(factory, CatalogShortcuts.Sheet(NewSong, "", "", "Errada;Artista;clipe;errada00001;4:75;"), "rock"))
            .Should().Be("Linha 5: duração inválida.\nNada foi importado: 1 linha com erro.");
        (await RefuseAsync(
            factory,
            CatalogShortcuts.Sheet(NewSong, "Errada;Artista;clipe;https://www.youtube.com@evil.com/watch?v=abcDEF123_-;4:38;"),
            "rock"))
            .Should().Be("Linha 3: vídeo do YouTube inválido.\nNada foi importado: 1 linha com erro.");

        // Ou uma linha da casa sem dizer o bar, ou um bar que não existe
        (await RefuseAsync(factory, CatalogShortcuts.Sheet(NewSong + "sim"), venue: null))
            .Should().Be("A coluna casa precisa de --venue.");
        (await RefuseAsync(factory, CatalogShortcuts.Sheet(NewSong), "samba")).Should().Be("Não achei esse bar.");

        // Ou um arquivo que não abre, ou que não é texto em UTF-8
        await RefuseMissingFileAsync(factory);
        (await RefuseAsync(factory, Spreadsheet(), "rock")).Should().Be(NotUtf8);
        (await RefuseAsync(factory, InWindows1252(CatalogShortcuts.Example), "rock")).Should().Be(NotUtf8);
        (await RefuseAsync(factory, [.. Encoding.Unicode.Preamble, .. Encoding.Unicode.GetBytes(CatalogShortcuts.Example)], "rock"))
            .Should().Be(NotUtf8);

        // Então nada foi gravado
        (await factory.ReadDatabaseAsync()).Should().Equal(database);
        (await factory.GetPlaylistAsync(rock)).Should().Equal(playlist);
        (await factory.SearchAsync(rock, "boate azul")).Should().BeEmpty();

        // E a música nova, sozinha, entra
        (await factory.ImportAsync(CatalogShortcuts.Sheet(NewSong))).Should().Be("Importada 1 música (1 nova, 0 atualizadas).");
        (await factory.SearchTitlesAsync(rock, "boate azul")).Should().Equal("Boate Azul");
    }

    private static Task<string> RefuseAsync(JukerApiFactory factory, string sheet, string? venue) =>
        RefuseAsync(factory, Encoding.UTF8.GetBytes(sheet), venue);

    private static async Task<string> RefuseAsync(JukerApiFactory factory, byte[] content, string? venue)
    {
        using var file = new SheetFile(content);
        string[] arguments = ["import-catalog", "--file", file.Path];
        return await factory.RunRefusedAsync(venue is null ? arguments : [.. arguments, "--venue", venue]);
    }

    private static async Task RefuseMissingFileAsync(JukerApiFactory factory)
    {
        using var file = new SheetFile(CatalogShortcuts.Example);
        foreach (var path in new[] { Path.Combine(file.Folder, "nada.csv"), file.Folder })
        {
            (await factory.RunRefusedAsync("import-catalog", "--file", path, "--venue", "rock"))
                .Should().Be($"Não consegui ler o arquivo {path}.");
        }
    }

    // O mínimo de uma pasta de trabalho do Excel: um zip com o XML dentro.
    private static byte[] Spreadsheet()
    {
        using var content = new MemoryStream();
        using (var zip = new ZipArchive(content, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("xl/worksheets/sheet1.xml");
            entry.LastWriteTime = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var sheet = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            sheet.Write("<worksheet><sheetData><row><c t=\"inlineStr\"><is><t>");
            sheet.Write(CatalogShortcuts.Example);
            sheet.Write("</t></is></c></row></sheetData></worksheet>");
        }

        return content.ToArray();
    }

    // O Windows-1252 escreve as letras do exemplo com os mesmos bytes do Latin-1, que o .NET já traz.
    private static byte[] InWindows1252(string text) => Encoding.Latin1.GetBytes(text);
}
