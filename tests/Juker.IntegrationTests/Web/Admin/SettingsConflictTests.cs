using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Duas pessoas salvando os Ajustes: a segunda não desfaz a primeira sem saber (SPEC-0050, seção 3).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0050:IT-01")]
public sealed class SettingsConflictTests(PostgresFixture db)
{
    [Fact]
    public async Task Repetir_o_envio_que_ja_valeu_da_certo_sem_aviso()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        var open = await ana.OpenSettingsAsync();

        // Dois toques em "Salvar", com o espaço que o teclado do celular deixa no fim do nome
        for (var tap = 0; tap < 2; tap++)
        {
            (await ana.SaveFromAsync(open, ("nome", "Rock Novo "), ("porComanda", 2))).ShouldBeSaved();
        }

        var after = await site.Factory.ReadSettingsAsync("rock");
        (after.Name, after.MaxPendingPerComanda).Should().Be(("Rock Novo", 2));
    }
}
