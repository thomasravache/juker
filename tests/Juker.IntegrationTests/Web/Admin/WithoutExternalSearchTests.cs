using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O painel num servidor sem a chave do YouTube: não há o que ligar nem desligar (SPEC-0014).</summary>
[Trait("Category", "Integration")]
public sealed class WithoutExternalSearchTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0014:CH-01")]
    public async Task Sem_a_chave_o_painel_nao_tem_a_caixa_do_YouTube()
    {
        await using var site = await AdminSite.OpenAsync(db, factory => factory.UseSetting("YouTube:ApiKey", ""));
        using var ana = await site.EnterAsync();

        foreach (var address in new[] { "/admin", "/admin/trecho" })
        {
            var page = (await ana.GetAsync(address)).ShouldBeOk();

            page.Text.Should().Contain("Pausar pedidos").And.NotContain("Aceitar músicas do YouTube");
            page.Html.Should().NotContain("role=\"checkbox\"").And.NotContain("/admin/youtube");
        }
    }
}
