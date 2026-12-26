using Microsoft.AspNetCore.Http;

namespace Juker.Web.Admin;

/// <summary>Os campos que as ações da tela "Agora" levam, como chegaram. Campo a mais fica de fora, e o que falta é nulo.</summary>
/// <remarks>Lido à mão porque o <c>[FromForm]</c> responde 400 ao envio sem campo nenhum, antes de a ação poder recusar.</remarks>
internal sealed record NowForm(string? RequestId, string? MediaId, string? Comanda, string? Accepting)
{
    /// <summary>O ASP.NET chama este método para dar à rota o parâmetro deste tipo.</summary>
    public static async ValueTask<NowForm> BindAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);

        var form = http.Request.HasFormContentType
            ? await http.Request.ReadFormAsync(http.RequestAborted).ConfigureAwait(false)
            : FormCollection.Empty;
        return new NowForm(form["requestId"], form["mediaId"], form["comanda"], form["aceitar"]);
    }
}
