using Microsoft.AspNetCore.Http;

namespace Juker.Web.Guest;

/// <summary>Os campos dos formulários do cliente, como chegaram. Campo a mais fica de fora, e o que falta é nulo.</summary>
/// <remarks>Lido à mão porque o <c>[FromForm]</c> responde 400 ao envio sem campo nenhum, antes de a ação poder recusar.</remarks>
internal sealed record GuestForm(
    string? Comanda, string? Code, string? MediaId, string? Query, string? SearchId, string? Origin, string? KaraokeSwitch, string? Vote,
    string? Link)
{
    /// <summary>O ASP.NET chama este método para dar à rota o parâmetro deste tipo.</summary>
    public static async ValueTask<GuestForm> BindAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);

        var form = http.Request.HasFormContentType ? await ReadAsync(http).ConfigureAwait(false) : FormCollection.Empty;
        return new GuestForm(
            form["comanda"], form["codigo"], form["mediaId"], form["q"], form["busca"], form["origem"], form["ligado"], form["valor"],
            form["link"]);
    }

    /// <summary>Formulário que não dá para ler é erro de quem mandou: 400, como o ASP.NET já responde, e não defeito nosso.</summary>
    private static async Task<IFormCollection> ReadAsync(HttpContext http)
    {
        try
        {
            return await http.Request.ReadFormAsync(http.RequestAborted).ConfigureAwait(false);
        }
        // A recusa do próprio ASP.NET também é IOException e já traz o status certo, como o 413 do corpo grande demais.
        catch (Exception unreadable) when (unreadable is InvalidDataException or (IOException and not BadHttpRequestException))
        {
            throw new BadHttpRequestException("O formulário não dá para ler.", unreadable);
        }
    }

    /// <summary>Só o nome: o código pode ser o passe, que não pode ir para o log.</summary>
    public override string ToString() => nameof(GuestForm);
}
