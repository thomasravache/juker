using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Security;
using Juker.TestKit;
using Juker.Web.Tv;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

[Trait("Category", "Integration")]
public sealed class TvLayoutTests(PostgresFixture db)
{
    private const string Route = "/_prova/layout-da-tv";

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-01")]
    public async Task O_layout_desenha_o_titulo_e_o_corpo_da_pagina_com_a_folha_da_TV()
    {
        // Dado uma página que usa o TvLayout, com título próprio
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<IStartupFilter>(
            new RoutesFilter(routes => routes.MapGet(Route, () => new RazorComponentResult<ProbePage>()).AllowAnonymous())));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(Route, UriKind.Relative), TestContext.Current.CancellationToken);

        // Então saem o título e o corpo dela, uma vez cada, e só os estilos de todos e da TV
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.ReadPageAsync();
        page.Should().StartWithEquivalentOf("<!DOCTYPE html>").And.ContainAll("<title>Prova da TV</title>", "<p>Corpo da prova</p>");
        page.Split("<title>").Should().HaveCount(2);
        page.IndexOf("Corpo da prova", StringComparison.Ordinal).Should().BeInRange(
            page.IndexOf("<main", StringComparison.Ordinal), page.IndexOf("</main>", StringComparison.Ordinal));
        PageContent.StylesheetsOf(page).Should().SatisfyRespectively(
            link => link.Should().MatchRegex(@"^/css/juker\.[^./]+\.css$"),
            link => link.Should().MatchRegex(@"^/css/tv\.[^./]+\.css$"));
        page.Should().NotContain("<script", "a TV não usa os scripts das outras telas");
    }

    [Layout(typeof(TvLayout))]
    private sealed class ProbePage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<PageTitle>(0);
            builder.AddAttribute(1, nameof(PageTitle.ChildContent), (RenderFragment)(title => title.AddContent(0, "Prova da TV")));
            builder.CloseComponent();
            builder.AddMarkupContent(2, "<p>Corpo da prova</p>");
        }
    }
}
