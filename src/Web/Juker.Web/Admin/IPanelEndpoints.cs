using Microsoft.AspNetCore.Routing;

namespace Juker.Web.Admin;

/// <summary>As rotas de uma página do painel. Quem as chama é o <see cref="PanelEndpoints"/>, com o acesso e a trava já postos.</summary>
internal interface IPanelEndpoints
{
    void Map(IEndpointRouteBuilder panel);
}
