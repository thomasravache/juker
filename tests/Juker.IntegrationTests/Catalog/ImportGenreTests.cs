using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O gênero que a importação grava, troca, tira ou deixa como está (SPEC-0056, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ImportGenreTests(PostgresFixture db)
{
    private const string WrongGenre =
        "gênero inválido. Use rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel ou blues-jazz.";

    // As linhas da planilha antiga, de seis colunas. Na de sete, cada uma ganha a célula do gênero no fim.
    private const string Evidencias = "Evidências;Chitãozinho & Xororó;clipe;evidencias1;4:38;";
    private const string TempoPerdido = "Tempo Perdido;Legião Urbana;letra;tempoPerd1d;5:02;";
    private const string Garcom = "Garçom;Reginaldo Rossi;ao-vivo;garcomVid01;4:20;";
    private const string BoateAzul = "Boate Azul;Bruno & Marrone;clipe;boateAzul01;3:50;";

    private static readonly string Example =
        GenreShortcuts.Sheet($"{Evidencias};sertanejo", $"{TempoPerdido};rock,pop", $"{Garcom};");

    private static readonly (string, Genres)[] ExampleGenres =
        [("evidencias1", Genres.Sertanejo), ("tempoPerd1d", Genres.Rock | Genres.Pop), ("garcomVid01", Genres.None)];

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-01")]
    public async Task Cada_musica_fica_com_os_generos_da_linha_e_a_saida_conta_as_que_ficaram_sem()
    {
        // Dado o catálogo vazio
        await using var factory = new JukerApiFactory(db);

        // Quando a planilha de sete colunas é importada
        var output = await factory.ImportAsync(Example);

        // Então a saída conta a que ficou sem gênero, e o banco tem os gêneros de cada uma
        output.Should().Be("Importadas 3 músicas (3 novas, 0 atualizadas). Sem gênero: 1.");
        await factory.ShouldHaveGenresAsync(ExampleGenres);
    }

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-01")]
    public async Task Planilha_sem_a_coluna_nao_muda_genero_nenhum_e_a_musica_nova_entra_sem()
    {
        // Dado o catálogo com gêneros
        await using var factory = new JukerApiFactory(db);
        await factory.ImportAsync(Example);

        // Quando as mesmas músicas chegam na planilha de seis colunas, com mais uma
        var output = await factory.ImportAsync(CatalogShortcuts.Sheet(Evidencias, TempoPerdido, Garcom, BoateAzul));

        // Então as três continuam com o que tinham, e a saída não fala de gênero
        output.Should().Be("Importadas 4 músicas (1 nova, 3 atualizadas).");
        await factory.ShouldHaveGenresAsync([.. ExampleGenres, ("boateAzul01", Genres.None)]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-01")]
    public async Task Com_a_coluna_o_genero_passa_a_ser_o_da_linha_e_a_celula_vazia_tira_o_que_a_musica_tinha()
    {
        // Dado o catálogo com gêneros
        await using var factory = new JukerApiFactory(db);
        await factory.ImportAsync(Example);

        // Quando a célula de "Evidências" chega vazia, então só ela perde o gênero, e só ela é contada
        (await factory.ImportAsync(GenreShortcuts.Sheet($"{Evidencias};", $"{TempoPerdido};rock,pop")))
            .Should().Be("Importadas 2 músicas (0 novas, 2 atualizadas). Sem gênero: 1.");
        await factory.ShouldHaveGenresAsync(
            ("evidencias1", Genres.None), ("tempoPerd1d", Genres.Rock | Genres.Pop), ("garcomVid01", Genres.None));

        // E um gênero diferente troca os de antes, sem somar. Com todas as linhas preenchidas, não há o que contar
        (await factory.ImportAsync(GenreShortcuts.Sheet($"{TempoPerdido};mpb", $"{Garcom};brega")))
            .Should().Be("Importadas 2 músicas (0 novas, 2 atualizadas).");
        await factory.ShouldHaveGenresAsync(
            ("evidencias1", Genres.None), ("tempoPerd1d", Genres.Mpb), ("garcomVid01", Genres.Brega));
    }

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-01")]
    public async Task Com_uma_linha_errada_sai_o_motivo_e_nada_e_importado()
    {
        // Dado o catálogo com gêneros. Uma hora depois, qualquer gravação apareceria no banco
        await using var factory = new JukerApiFactory(db);
        await factory.ImportAsync(Example);
        factory.Time.Advance(TimeSpan.FromHours(1));
        var database = await factory.ReadDatabaseAsync();

        // Quando um gênero não existe ou falta uma coluna, junto com uma linha certa que mudaria o gênero
        (await factory.ImportRefusedAsync(GenreShortcuts.Sheet($"{Evidencias};pop", $"{BoateAzul};roque")))
            .Should().Be($"Linha 3: {WrongGenre}\nNada foi importado: 1 linha com erro.");
        (await factory.ImportRefusedAsync(GenreShortcuts.Sheet(BoateAzul, $"{Evidencias};pop")))
            .Should().Be("Linha 2: são 7 colunas, e esta tem 6.\nNada foi importado: 1 linha com erro.");

        // Então nada foi gravado
        (await factory.ReadDatabaseAsync()).Should().Equal(database);
        await factory.ShouldHaveGenresAsync(ExampleGenres);
    }

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-01")]
    public async Task A_conta_das_sem_genero_vem_no_fim_depois_da_playlist_da_casa()
    {
        // Dado o Bar do Rock
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando a planilha de sete colunas traz duas músicas da casa, então a playlist é montada como sempre
        var output = await factory.ImportAsync(
            GenreShortcuts.Sheet($"{Evidencias}sim;sertanejo", $"{TempoPerdido};", $"{Garcom}sim;"), "rock");

        output.Should().Be("Importadas 3 músicas (3 novas, 0 atualizadas). Playlist da casa: 2. Sem gênero: 2.");
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências", "Garçom");
    }
}
