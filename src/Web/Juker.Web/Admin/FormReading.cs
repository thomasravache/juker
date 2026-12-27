using Microsoft.AspNetCore.Http;

namespace Juker.Web.Admin;

/// <summary>A leitura dos formulários do painel.</summary>
/// <remarks>À mão porque o <c>[FromForm]</c> responde 400 ao envio sem campo nenhum, antes de a ação poder recusar.</remarks>
internal static class FormReading
{
    /// <summary>Os campos como chegaram; o que falta é nulo. Formulário com caractere inválido vale como vazio.</summary>
    public static async ValueTask<IFormCollection> ReadFieldsAsync(this HttpContext http)
    {
        if (!http.Request.HasFormContentType)
        {
            return FormCollection.Empty;
        }

        try
        {
            return await http.Request.ReadFormAsync(http.RequestAborted).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            // O ASP.NET não lê o formulário com o caractere nulo: a ação recusa, como faz com o campo vazio.
            return FormCollection.Empty;
        }
        // Formulário cortado no meio é erro de quem mandou. A recusa do próprio ASP.NET também é IOException e já traz o status.
        catch (IOException unreadable) when (unreadable is not BadHttpRequestException)
        {
            throw new BadHttpRequestException("O formulário não dá para ler.", unreadable);
        }
    }
}
