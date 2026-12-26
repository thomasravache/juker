using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Security;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Toda rota do painel é só da equipe. As rotas saem do próprio host: a nova sem proteção também é tentada.</summary>
[Trait("Category", "Integration")]
public sealed partial class AccessTests(PostgresFixture db)
{
    private const string SignIn = "/admin/entrar";
    private const string SignOut = "POST /admin/sair";

    // As da tabela da seção 6, para a varredura não passar por estar vazia.
    private static readonly string[] StaffRoutes =
    [
        "GET /admin", "GET /admin/trecho", SignOut, "POST /admin/pular", "POST /admin/pausar", "POST /admin/continuar",
        "POST /admin/pedidos", "POST /admin/fila/{id}/remover", "POST /admin/vetar", "POST /admin/vetar/desfazer",
        "POST /admin/bloquear", "POST /admin/desbloquear", "POST /admin/recomecar",
    ];

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-02")]
    public async Task Sem_sessao_ou_com_a_do_cliente_toda_rota_leva_a_entrar_e_nada_muda()
    {
        // Dado a comanda 12 tocando, a 7 esperando e os endereços do painel que o host conhece
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var waiting = await site.RequestAsync(7, "Boate Azul");
        var routes = AdminRoutes(site.Factory.Services);
        routes.Select(route => route.Name).Should().Contain(StaffRoutes);

        // Então cada um pede a sessão da equipe
        routes.Where(route => !route.IsForStaffOnly).Select(route => route.Name).Should().BeEmpty();

        // E, chamado com dados que valem, sem sessão e com a de quem entrou pela comanda 12, só leva à tela de entrar
        var guest = (await site.EnterAsGuestAsync(12, (await site.PinAsync()).Pass)).Value.Token;
        using var anonymous = site.Browser();
        using var customer = site.Browser();
        customer.Http.UseSession(AccessPolicies.Guest, guest);
        using var disguised = site.Browser();
        disguised.Http.UseSession(AccessPolicies.Staff, guest);
        var before = await site.ReadStateAsync(site.Rock);
        foreach (var route in routes)
        {
            foreach (var browser in new[] { anonymous, customer, disguised })
            {
                using var refused = await CallAsync(browser, route, waiting.RequestId, playing.RequestId, waiting.Media.MediaId);
                await refused.ShouldAskToEnterAsync(SignIn);
                (await site.ReadStateAsync(site.Rock)).Should().Equal(before, "{0} não pode mudar nada", route.Name);
            }
        }

        // E a sessão do cliente continua valendo para ele
        (await site.FindGuestAsync(guest)).Should().NotBeNull();

        // E com a da Ana todas respondem; sair fica para o fim, que a encerra
        using var ana = await site.EnterAsync();
        (await ana.OpenAsync()).ShouldBeOk();
        foreach (var route in routes.OrderBy(route => string.Equals(route.Name, SignOut, StringComparison.Ordinal)))
        {
            using var answer = await CallAsync(ana, route, waiting.RequestId, playing.RequestId, waiting.Media.MediaId);
            if (string.Equals(route.Name, SignOut, StringComparison.Ordinal))
            {
                answer.StatusCode.Should().Be(HttpStatusCode.SeeOther);
                continue;
            }

            ((int)answer.StatusCode).Should().BeOneOf([200, 303, 422], "{0} atende a equipe", route.Name);
            (answer.Headers.Location?.OriginalString).Should().NotBe(SignIn, "{0} atende a equipe", route.Name);
        }
    }

    private static List<AdminRoute> AdminRoutes(IServiceProvider services) =>
    [
        .. services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(route => (Route: route, Path: $"/{Constraint().Replace(route.RoutePattern.RawText ?? "", "}").Trim('/')}"))
            .Where(found => $"{found.Path}/".StartsWith("/admin/", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(found.Path, SignIn, StringComparison.Ordinal))
            .SelectMany(found => (found.Route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET", "POST"])
                .Select(method => new AdminRoute(method, found.Path, IsForStaffOnly(found.Route)))),
    ];

    // O {id:guid} do endereço vira {id}, como na tabela da seção 6.
    [GeneratedRegex(":[^}]*}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Constraint();

    private static bool IsForStaffOnly(RouteEndpoint route) =>
        route.Metadata.GetMetadata<IAllowAnonymous>() is null
        && route.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => string.Equals(data.Policy, AccessPolicies.Staff, StringComparison.Ordinal));

    /// <summary>Chama a rota com todos os campos do painel, cada um com um valor que muda alguma coisa neste bar.</summary>
    private static async Task<HttpResponseMessage> CallAsync(PanelClient browser, AdminRoute route, Guid waiting, Guid playing, Guid song)
    {
        using var request = new HttpRequestMessage(new HttpMethod(route.Method), route.Path.Replace("{id}", $"{waiting}", StringComparison.Ordinal));
        if (!string.Equals(route.Method, "GET", StringComparison.Ordinal))
        {
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["requestId"] = $"{playing}",
                ["mediaId"] = $"{song}",
                ["comanda"] = "12",
                ["aceitar"] = "0",
            });
        }

        return await browser.Http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed record AdminRoute(string Method, string Path, bool IsForStaffOnly)
    {
        public string Name => $"{Method} {Path}";
    }
}
