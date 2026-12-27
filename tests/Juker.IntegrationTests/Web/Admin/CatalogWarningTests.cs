using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O aviso da tela "Agora" quando o catálogo está sem conferência há mais de 7 dias (SPEC-0038, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class CatalogWarningTests(PostgresFixture db)
{
    private const string Unchecked = "que o catálogo não é conferido no YouTube";
    private const string EightDays = $"Faz 8 dias {Unchecked}. Avise quem instalou o Juker.";

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-06")]
    public async Task Avisa_depois_de_8_dias_fora_do_trecho_e_some_quando_a_conferencia_volta()
    {
        // Dado uma música importada, o código juker000001, e nenhuma conferência desde então
        using var youtube = new FakeHttpServer();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.UseRecordings(youtube, "check-painel"));
        await site.AddSongsAsync(["Boate Azul"]);

        // Quando a Ana entra 8 dias depois, então a página avisa, e o trecho ao vivo não
        site.Factory.Time.Advance(TimeSpan.FromDays(8));
        using var ana = await site.EnterAsync();
        (await ana.OpenAsync()).ShouldBeOk().Text.Should().Contain(EightDays);
        (await ana.GetAsync("/admin/trecho")).ShouldBeOk().Text.Should().Contain("Código da TV").And.NotContain(Unchecked);

        // E continua na página que mostra o erro de uma ação, abaixo dele
        var refused = await ana.SendAsync("/admin/desbloquear", ("comanda", "abc"));
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Text.Should().Contain($"Comanda inválida. {EightDays}");

        // Quando check-catalog roda, com o YouTube respondendo, então o aviso some
        (await site.Factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 0 mudaram.");
        (await ana.OpenAsync()).ShouldBeOk().Text.Should().Contain("Código da TV").And.NotContain(Unchecked);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-06")]
    public async Task Sem_musica_importada_nao_ha_aviso()
    {
        await using var site = await AdminSite.OpenAsync(db);
        site.Factory.Time.Advance(TimeSpan.FromDays(45));
        using var ana = await site.EnterAsync();

        (await ana.OpenAsync()).ShouldBeOk().Text.Should().Contain("Código da TV").And.NotContain(Unchecked);
    }
}
