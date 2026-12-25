namespace Juker.Host.Security;

/// <summary>As páginas do cliente, em <c>/b/{slug}/**</c>: o bar delas é o do endereço.</summary>
internal static class GuestAddress
{
    private const string Area = "/b";

    public static bool Contains(PathString path) => path.StartsWithSegments(Area, StringComparison.OrdinalIgnoreCase);

    /// <summary>O <c>slug</c> da rota em <c>/b/{slug}/**</c>, decodificado, ou nulo fora dela.</summary>
    public static string? SlugOf(HttpContext http) =>
        Contains(http.Request.Path) ? http.Request.RouteValues["slug"] as string : null;

    /// <summary>A entrada do bar. Codificada: o Kestrel recusa letra com acento em cabeçalho.</summary>
    public static string EntryOf(string slug) => $"{Area}/{Uri.EscapeDataString(slug)}";
}
