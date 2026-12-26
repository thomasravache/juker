using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.Fakes;
using Juker.IntegrationTests.Security;
using Juker.TestKit;
using Juker.Web.Admin;
using Juker.Web.Guest;
using Juker.Web.Tv;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web.Live;

/// <summary>Os três layouts à volta de uma página de prova.</summary>
[Trait("Category", "Integration")]
public sealed partial class LayoutTests(PostgresFixture db)
{
    private static readonly string[] Scripts = ["js/live.js", "js/page.js"];

    [Fact]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Cliente_e_painel_desenham_titulo_e_corpo_e_carregam_os_dois_scripts_e_a_TV_nao_carrega()
    {
        // Dado uma página de prova em cada layout
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services
            .AddJukerFakes()
            .AddSingleton<IStartupFilter>(new RoutesFilter(routes =>
            {
                routes.MapGet("/prova/cliente", () => PageIn(typeof(GuestLayout))).AllowAnonymous();
                routes.MapGet("/prova/painel", () => PageIn(typeof(AdminLayout))).AllowAnonymous();
                routes.MapGet("/prova/tv", () => PageIn(typeof(TvLayout))).AllowAnonymous();
            })));
        using var client = factory.CreateClient();

        // Quando elas abrem, então o título é o da página, e o corpo está dentro do main
        var guest = await ReadAsync(client, "/prova/cliente");
        var admin = await ReadAsync(client, "/prova/painel");
        var tv = await ReadAsync(client, "/prova/tv");
        foreach (var page in new[] { guest, admin, tv })
        {
            Title().Matches(page).Select(match => match.Groups["text"].Value).Should().Equal("Prova · Juker");
            MainElement().Matches(page).Should().ContainSingle().Which.Value.Should().Contain("<p>Corpo da prova</p>");
        }

        // E o cliente e o painel carregam os dois scripts, uma vez cada; a TV, nenhum
        foreach (var script in Scripts)
        {
            PageScripts.In(guest).Should().ContainSingle(source => PageScripts.IsFor(source, script), "o cliente carrega {0}", script);
            PageScripts.In(admin).Should().ContainSingle(source => PageScripts.IsFor(source, script), "o painel carrega {0}", script);
        }

        tv.Should().NotContain("js/live").And.NotContain("js/page");
    }

    private static RazorComponentResult<LayoutView> PageIn(Type layout) => new(new Dictionary<string, object?>(StringComparer.Ordinal)
    {
        [nameof(LayoutView.Layout)] = layout,
        [nameof(LayoutView.ChildContent)] = (RenderFragment)(builder =>
        {
            builder.OpenComponent<PageTitle>(0);
            builder.AddAttribute(1, nameof(PageTitle.ChildContent), (RenderFragment)(title => title.AddContent(0, "Prova · Juker")));
            builder.CloseComponent();
            builder.OpenElement(2, "p");
            builder.AddContent(3, "Corpo da prova");
            builder.CloseElement();
        }),
    });

    private static async Task<string> ReadAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.ReadPageAsync();
    }

    [GeneratedRegex("<title>(?<text>.*?)</title>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Title();

    [GeneratedRegex("<main\\b.*?</main>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MainElement();
}
