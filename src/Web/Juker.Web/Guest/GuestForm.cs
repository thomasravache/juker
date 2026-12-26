using Microsoft.AspNetCore.Http;

namespace Juker.Web.Guest;

/// <summary>Os campos dos formulários do cliente, como chegaram. Campo a mais fica de fora, e o que falta é nulo.</summary>
/// <remarks>Lido à mão porque o <c>[FromForm]</c> responde 400 ao envio sem campo nenhum, antes de a ação poder recusar.</remarks>
internal sealed record GuestForm(string? Comanda, string? Code, string? MediaId, string? Query)
{
    /// <summary>O ASP.NET chama este método para dar à rota o parâmetro deste tipo.</summary>
    public static async ValueTask<GuestForm> BindAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);

        var form = http.Request.HasFormContentType
            ? await http.Request.ReadFormAsync(http.RequestAborted).ConfigureAwait(false)
            : FormCollection.Empty;
        return new GuestForm(form["comanda"], form["codigo"], form["mediaId"], form["q"]);
    }

    /// <summary>Só o nome: o código pode ser o passe, que não pode ir para o log.</summary>
    public override string ToString() => nameof(GuestForm);
}
