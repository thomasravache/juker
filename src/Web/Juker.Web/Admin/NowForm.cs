using Microsoft.AspNetCore.Http;

namespace Juker.Web.Admin;

/// <summary>Os campos que as ações da tela "Agora" levam, como chegaram. Campo a mais fica de fora, e o que falta é nulo.</summary>
internal sealed record NowForm(string? RequestId, string? MediaId, string? Comanda, string? Accepting)
{
    /// <summary>O ASP.NET chama este método para dar à rota o parâmetro deste tipo.</summary>
    public static async ValueTask<NowForm> BindAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);

        var form = await http.ReadFieldsAsync().ConfigureAwait(false);
        return new NowForm(form["requestId"], form["mediaId"], form["comanda"], form["aceitar"]);
    }
}
