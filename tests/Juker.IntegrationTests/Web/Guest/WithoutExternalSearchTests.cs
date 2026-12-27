using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>A tela Buscar num servidor sem a chave do YouTube: nada de fora do catálogo aparece nela (SPEC-0014).</summary>
[Trait("Category", "Integration")]
public sealed class WithoutExternalSearchTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0014:CH-01")]
    public async Task Sem_a_chave_Buscar_so_fala_do_catalogo_do_bar()
    {
        // Dado o servidor sem a chave, com "Evidências" no catálogo e na playlist da casa
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseSetting("YouTube:ApiKey", ""));
        await site.AddSongsAsync([], house: ["Evidências"]);
        using var phone = await site.EnterAsync(12);

        // Quando a comanda 12 abre Buscar sem texto, com um que o catálogo tem e com um que não tem
        var suggestions = (await phone.GetAsync("/b/rock/buscar")).ShouldBeOk();
        var found = (await phone.GetAsync("/b/rock/buscar?q=evidencias")).ShouldBeOk();
        var nothing = (await phone.GetAsync("/b/rock/buscar?q=boate%20azul")).ShouldBeOk();

        // Então vê a sugestão, a música com "Pedir" e o aviso de que não achou
        suggestions.Rows(GuestTexts.Suggestions).Should().ContainSingle().Which.Should().Contain("Evidências");
        found.Songs.Should().ContainSingle().Which.Should().Contain("Evidências").And.EndWith("Pedir");
        nothing.Songs.Should().BeEmpty();
        nothing.Text.Should().Contain("Não achamos “boate azul” no catálogo do bar. Tente só o nome da música ou do artista.");

        // E nenhuma das três fala da busca no YouTube
        foreach (var page in new[] { suggestions, found, nothing })
        {
            page.Buttons.Should().Contain("Buscar").And.NotContain(button => button.Contains("YouTube", StringComparison.Ordinal));
            page.Text.Should().NotContain("buscas nesta noite").And.NotContain("busca nesta noite");
            page.Html.Should().NotContain("/b/rock/youtube");
        }
    }
}
