using Microsoft.AspNetCore.Http;

namespace Juker.Web.Components;

internal static class Redirects
{
    /// <summary>303: o navegador abre este endereço por GET, e recarregar não repete o envio.</summary>
    public static IResult SeeOther(this HttpContext http, string address)
    {
        http.Response.Headers.Location = address;
        return TypedResults.StatusCode(StatusCodes.Status303SeeOther);
    }
}
