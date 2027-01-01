using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O gênero da música que veio do YouTube: nasce vazio, e só a planilha o muda (SPEC-0056, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalGenreTests(PostgresFixture db)
{
    private static readonly FakeVideo Studio = new("estudio0001", "Boate Azul (Ao Vivo)") { Channel = "Bruno & Marrone Oficial", Duration = "PT3M25S" };

    private static readonly string StudioAsPop = GenreShortcuts.Sheet($"Boate Azul;Bruno & Marrone;clipe;{Studio.Id};3:25;;pop");

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-01")]
    public async Task Musica_trazida_por_busca_ou_por_link_nasce_sem_genero_e_importada_recebe_o_da_planilha()
    {
        // Dado um vídeo que uma busca acha e outro que só chega por link
        var linked = new FakeVideo("sohporlink2", "Xote Inventado");
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio).Knows(linked);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando a comanda 12 os traz, então os dois nascem sem gênero
        (await factory.FindOutsideAsync(rock, 12, "Boate Azul")).Items.Should().ContainSingle();
        (await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo(linked.Id))).ExternalId.Should().Be(linked.Id);
        await factory.ShouldHaveGenresAsync((Studio.Id, Genres.None), (linked.Id, Genres.None));

        // E o que é importado fica com o da planilha
        (await factory.ImportAsync(StudioAsPop)).Should().Be("Importada 1 música (0 novas, 1 atualizada).");
        await factory.ShouldHaveGenresAsync((Studio.Id, Genres.Pop), (linked.Id, Genres.None));
    }

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-01")]
    public async Task Nem_outra_busca_nem_o_link_nem_a_conferencia_diaria_mudam_o_genero()
    {
        // Dado o vídeo que uma busca trouxe e que depois foi importado com pop
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio).Finds("Bruno e Marrone", Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.FindOutsideAsync(rock, 12, "Boate Azul");
        await factory.ImportAsync(StudioAsPop);

        // Quando outra busca, que vai ao YouTube, também o acha
        (await factory.FindOutsideAsync(rock, 7, "Bruno e Marrone")).Items.Should().ContainSingle().Which.ExternalId.Should().Be(Studio.Id);
        youtube.Searches.Should().HaveCount(2);
        await factory.ShouldHaveGenresAsync((Studio.Id, Genres.Pop));

        // E uma comanda cola o link dele
        (await factory.PasteAsync(rock, 7, LinkShortcuts.LinkTo(Studio.Id))).Title.Should().Be("Boate Azul");
        await factory.ShouldHaveGenresAsync((Studio.Id, Genres.Pop));

        // E a conferência do dia seguinte grava a duração nova, então ele continua com Pop
        youtube.Knows(Studio with { Duration = "PT3M40S" });
        await factory.RunJobsAfterAsync(TimeSpan.FromDays(1));
        (await factory.SearchByTitleAsync(rock, "Boate Azul")).Duration.Should().Be(new TimeSpan(0, 3, 40));
        await factory.ShouldHaveGenresAsync((Studio.Id, Genres.Pop));
    }
}
