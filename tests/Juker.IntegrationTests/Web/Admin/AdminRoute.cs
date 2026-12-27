using System.Text.RegularExpressions;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Uma rota do painel, tirada do próprio host: a nova também é tentada.</summary>
internal sealed partial record AdminRoute(string Method, string Path, bool IsForStaffOnly)
{
    private const string SignIn = "/admin/entrar";

    public string Name => $"{Method} {Path}";

    /// <summary>As de <c>/admin</c> e <c>/admin/**</c>, menos a de entrar.</summary>
    public static List<AdminRoute> AllOf(IServiceProvider services) =>
    [
        .. services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(route => (Route: route, Path: $"/{Constraint().Replace(route.RoutePattern.RawText ?? "", "}").Trim('/')}"))
            .Where(found => $"{found.Path}/".StartsWith("/admin/", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(found.Path, SignIn, StringComparison.Ordinal))
            .SelectMany(found => (found.Route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET", "POST"])
                .Select(method => new AdminRoute(method, found.Path, HasOnlyStaffPolicy(found.Route)))),
    ];

    private static bool HasOnlyStaffPolicy(RouteEndpoint route) =>
        route.Metadata.GetMetadata<IAllowAnonymous>() is null
        && route.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => string.Equals(data.Policy, AccessPolicies.Staff, StringComparison.Ordinal));

    // O {id:guid} do endereço vira {id}, como na tabela da SPEC-0023.
    [GeneratedRegex(":[^}]*}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Constraint();
}
