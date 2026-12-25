using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Harness;

[Trait("Category", "Unit")]
public sealed class MissingBrowserTests
{
    private const string WebKitReason = "WebKit não instalado nesta máquina; o CI roda este teste.";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [Trait("Spec", "SPEC-0031:UT-01")]
    public void WebKit_que_falta_fora_do_CI_pula_o_teste_com_o_motivo_fixo(string? ci)
    {
        // Dado o WebKit não instalado e a variável CI ausente ou vazia, quando a decisão é tomada, então o teste é pulado
        MissingBrowser.SkipReason(BrowserKind.WebKit, installed: false, ci).Should().Be(WebKitReason);
    }

    [Theory]
    [InlineData(BrowserKind.WebKit, false, "true")]
    [InlineData(BrowserKind.WebKit, true, null)]
    [InlineData(BrowserKind.WebKit, true, "")]
    [InlineData(BrowserKind.WebKit, true, "true")]
    [InlineData(BrowserKind.Chromium, false, null)]
    [InlineData(BrowserKind.Chromium, false, "")]
    [InlineData(BrowserKind.Chromium, false, "true")]
    [InlineData(BrowserKind.Chromium, true, null)]
    [InlineData(BrowserKind.Chromium, true, "")]
    [InlineData(BrowserKind.Chromium, true, "true")]
    [Trait("Spec", "SPEC-0031:UT-01")]
    public void Os_outros_casos_seguem_para_o_Playwright(BrowserKind kind, bool installed, string? ci)
    {
        // Dado qualquer outro caso da tabela, quando a decisão é tomada, então não há pulo: o Playwright abre ou dá o erro
        MissingBrowser.SkipReason(kind, installed, ci).Should().BeNull();
    }
}
