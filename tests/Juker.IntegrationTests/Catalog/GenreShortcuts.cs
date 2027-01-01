using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A planilha com a coluna <c>genero</c> e o gênero que cada música tem no banco (SPEC-0056).</summary>
internal static class GenreShortcuts
{
    public const string Header = $"{CatalogShortcuts.Header};genero";

    /// <summary>Uma planilha com o cabeçalho de sete colunas e estas linhas.</summary>
    public static string Sheet(params string[] lines) => string.Join('\n', [Header, .. lines]);

    /// <summary>O catálogo tem estas músicas, e só elas, cada uma com estes gêneros.</summary>
    public static async Task ShouldHaveGenresAsync(this JukerApiFactory factory, params (string VideoId, Genres Genres)[] songs) =>
        (await ReadGenresAsync(factory)).Should().BeEquivalentTo(songs);

    /// <summary>Os gêneros de cada música do banco, pelo código do vídeo.</summary>
    public static async Task<IReadOnlyList<(string VideoId, Genres Genres)>> ReadGenresAsync(this JukerApiFactory factory)
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;
        await using var dataSource = NpgsqlDataSource.Create(connectionString);

        // O que fica no banco é o número do contrato: gênero guardado como texto, ou nulo, não passa daqui.
        await using var command = dataSource.CreateCommand($"SELECT external_id, {GenreColumn()}::int FROM catalog.media");
        await using var reader = await command.ExecuteReaderAsync(ct);
        var songs = new List<(string, Genres)>();
        while (await reader.ReadAsync(ct))
        {
            songs.Add((reader.GetString(0), (Genres)reader.GetInt32(1)));
        }

        return songs;
    }

    // O nome da coluna é livre: quem o diz é o modelo do módulo.
    private static string GenreColumn()
    {
        using var catalog = DbContextDiscovery.Create(DbContextDiscovery.ContextTypes().Single(type => type.Name is "CatalogDbContext"));
        var genres = catalog.Model.GetEntityTypes().Single(entity => entity.GetTableName() is "media")
            .GetProperties().SingleOrDefault(property => property.ClrType == typeof(Genres));
        genres.Should().NotBeNull("a tabela das músicas tem de guardar o gênero de cada uma");
        return genres!.GetColumnName();
    }
}
