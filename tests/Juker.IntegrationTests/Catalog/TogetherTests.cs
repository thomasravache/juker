using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class TogetherTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0015:IT-02")]
    [Trait("Spec", "SPEC-0015:IT-06")]
    public async Task Importacoes_e_vetos_ao_mesmo_tempo_dao_no_mesmo_que_um_depois_do_outro()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        using var file = new SheetFile(CatalogShortcuts.Example);

        // Quando a mesma planilha é importada várias vezes no mesmo instante, então só uma acha as músicas novas
        var outputs = await factory.RunTogetherAsync("import-catalog", "--file", file.Path, "--venue", "rock");
        outputs.Should().ContainSingle(output => output == "Importadas 5 músicas (5 novas, 0 atualizadas). Playlist da casa: 3.");
        outputs.Distinct(StringComparer.Ordinal).Should().BeEquivalentTo(
            "Importadas 5 músicas (5 novas, 0 atualizadas). Playlist da casa: 3.",
            "Importadas 5 músicas (0 novas, 5 atualizadas). Playlist da casa: 3.");
        var playlist = await factory.GetPlaylistAsync(rock);
        playlist.Select(song => song.Title).Should().Equal("Evidências", "Doce Menina; ao vivo", "Tempo Perdido");

        // E o mesmo veto, repetido no mesmo instante, não é erro
        const int Runs = 8;
        var ct = TestContext.Current.CancellationToken;
        var together = new Rendezvous(Runs);
        await Task.WhenAll(Enumerable.Range(0, Runs).Select(_ => Task.Run(
            async () =>
            {
                await together.ArriveAsync(ct);
                await factory.SetBannedAsync(rock, playlist[0].MediaId, banned: true);
            },
            ct)));
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Doce Menina; ao vivo", "Tempo Perdido");
    }
}
