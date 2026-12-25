using Microsoft.AspNetCore.Routing;

namespace Juker.Web;

/// <summary>As rotas de uma área das telas. Basta existir, com construtor vazio: o <c>MapJukerWeb</c> a encontra (SPEC-0007).</summary>
public interface IWebEndpoints
{
    void Map(IEndpointRouteBuilder routes);
}
