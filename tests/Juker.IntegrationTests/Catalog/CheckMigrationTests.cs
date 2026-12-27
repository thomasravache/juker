using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O catálogo que já existia quando a conferência chegou (SPEC-0038, seção 8).</summary>
[Trait("Category", "Integration")]
public sealed class CheckMigrationTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0038:IT-05")]
    public async Task Musica_que_ja_existia_nasce_conferida_na_hora_em_que_foi_importada()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await db.CreateDatabaseAsync();
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("confereJ001", "Evidências (Clipe Oficial)") { Channel = "Canal", Duration = "PT4M" },
            new FakeVideo("confereJ003", "Garçom") { Channel = "Canal", Duration = "PT4M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.UseSetting("ConnectionStrings:juker", connectionString);
        factory.UseSetting("Database:MigrateOnStartup", bool.TrueString);
        var now = factory.Time.GetUtcNow();

        // Dado o banco parado na migration anterior, com uma música de 30 horas e duas de 10, a última fora do ar
        await using (var catalog = DbContextDiscovery.Create(DbContextDiscovery.ContextTypes().Single(type => type.Name is "CatalogDbContext")))
        {
            catalog.Database.SetConnectionString(connectionString);
            await catalog.Database.MigrateAsync("ExternalSearch", ct);
        }

        var evidencias = Guid.NewGuid();
        var garcom = Guid.NewGuid();
        await using (var dataSource = NpgsqlDataSource.Create(connectionString))
        await using (var command = dataSource.CreateCommand(
            """
            INSERT INTO catalog.media (id, external_id, title, artist, kind, duration, available, imported_at)
            VALUES ($1, 'confereJ001', 'Evidências', 'Canal', 'Clip', '4 minutes', true, $4),
                   ($2, 'confereJ002', 'Boate Azul', 'Canal', 'Clip', '4 minutes', true, $5),
                   ($3, 'confereJ003', 'Garçom', 'Canal', 'Clip', '4 minutes', false, $5)
            """))
        {
            command.Parameters.AddWithValue(evidencias);
            command.Parameters.AddWithValue(Guid.NewGuid());
            command.Parameters.AddWithValue(garcom);
            command.Parameters.AddWithValue(now.AddHours(-30));
            command.Parameters.AddWithValue(now.AddHours(-10));
            await command.ExecuteNonQueryAsync(ct);
        }

        // Quando o host novo sobe e atualiza o banco, então a conferência mais antiga é a importação mais antiga
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        (await factory.GetHealthAsync(rock)).Should().Be(new CatalogHealth(Songs: 3, Unplayable: 1, now.AddHours(-30)));

        // E a tarefa pergunta pela que está fora do ar e pela de 30 horas, mas não pela que toca e tem 10
        await factory.RunDailyJobsAsync();
        youtube.VideoLists.Select(call => call["id"]).Should().Equal("confereJ003,confereJ001");
        (await factory.GetHealthAsync(rock)).Should().Be(new CatalogHealth(Songs: 3, Unplayable: 0, now.AddHours(-10)));

        // Sem falha na TV nem último título guardados: a que estava fora volta, e o título da planilha é correção
        (await factory.FindSongAsync(rock, garcom))!.Playable.Should().BeTrue();
        (await factory.FindSongAsync(rock, evidencias))!.Title.Should().Be("Evidências");
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-05")]
    public async Task Musica_gravada_pela_versao_anterior_nasce_conferida_agora()
    {
        // Dado o banco já atualizado
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await using var database = NpgsqlDataSource.Create(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!);

        // Quando a versão anterior, que não conhece as colunas novas, grava uma música
        var before = await ReadClockAsync(database, ct);
        await using (var command = database.CreateCommand(
            """
            INSERT INTO catalog.media (id, external_id, title, artist, kind, duration, available, is_external, imported_at)
            VALUES ($1, 'confereJ001', 'Evidências', 'Canal', 'Clip', '4 minutes', true, false, now())
            """))
        {
            command.Parameters.AddWithValue(Guid.NewGuid());
            await command.ExecuteNonQueryAsync(ct);
        }

        // Então a conferência dela é a hora da gravação, pelo relógio do banco: quem a preenche é ele
        var after = await ReadClockAsync(database, ct);
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    private static async Task<DateTimeOffset> ReadClockAsync(NpgsqlDataSource database, CancellationToken ct)
    {
        await using var command = database.CreateCommand("SELECT clock_timestamp()");
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return await reader.GetFieldValueAsync<DateTimeOffset>(0, ct);
    }
}
