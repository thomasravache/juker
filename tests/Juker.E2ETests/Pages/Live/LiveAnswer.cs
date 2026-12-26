namespace Juker.E2ETests.Pages.Live;

/// <summary>O que o navegador recebeu numa pergunta do trecho.</summary>
internal sealed class LiveAnswer
{
    /// <summary>O status do <c>fetch</c>: 0 num redirecionamento, nulo quando não houve resposta.</summary>
    public int? Status { get; set; }

    /// <summary>O corpo inteiro, com os acentos já em texto, tenha entrado na página ou não.</summary>
    public string? Text { get; set; }
}
