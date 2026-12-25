using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Juker.Web.Home;

/// <summary>A página inicial e a página de erro, que são de todas as áreas.</summary>
internal sealed class HomeEndpoints : IWebEndpoints
{
    public void Map(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/", () => new RazorComponentResult<HomePage>()).AllowAnonymous();

        // Qualquer método: a segunda passada de um erro mantém o do pedido.
        routes.Map("/erro", ShowError).AllowAnonymous();
    }

    private static RazorComponentResult<ErrorPage> ShowError(HttpContext http)
    {
        // Na segunda passada o status da recusa já está na resposta. 200 é de quem abriu o endereço direto.
        var status = http.Response.StatusCode == StatusCodes.Status200OK
            ? StatusCodes.Status404NotFound
            : http.Response.StatusCode;
        return new RazorComponentResult<ErrorPage>(new { Message = MessageOf(status) }) { StatusCode = status };
    }

    private static string MessageOf(int status) => status switch
    {
        StatusCodes.Status404NotFound => "Página não encontrada.",
        StatusCodes.Status403Forbidden => "Não deu para fazer isso a partir de outro site.",
        StatusCodes.Status429TooManyRequests => "Muitos toques em pouco tempo. Espere um minuto e tente de novo.",
        _ => "Algo deu errado. Tente de novo.",
    };
}
