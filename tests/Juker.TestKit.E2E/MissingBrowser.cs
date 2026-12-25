namespace Juker.TestKit.E2E;

/// <summary>Decide o que fazer com o teste quando o navegador pode faltar na máquina (SPEC-0031, seção 6).</summary>
internal static class MissingBrowser
{
    private const string WebKitReason = "WebKit não instalado nesta máquina; o CI roda este teste.";

    /// <summary>
    /// O motivo do pulo, ou nulo quando o teste segue para o Playwright. <paramref name="ci"/> é o valor da variável
    /// <c>CI</c> (nulo quando ausente).
    /// </summary>
    public static string? SkipReason(BrowserKind kind, bool installed, string? ci) =>
        kind == BrowserKind.WebKit && !installed && string.IsNullOrEmpty(ci) ? WebKitReason : null;
}
