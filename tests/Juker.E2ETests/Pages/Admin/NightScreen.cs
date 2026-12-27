using System.Text.RegularExpressions;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Admin;

/// <summary>A página "Resumo da noite" do painel (SPEC-0039).</summary>
internal sealed class NightScreen(IPage page) : PageObject(page)
{
    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Resumo da noite", Exact = true });

    public ILocator TopSongs => ItemsOf("Mais pedidas");

    public ILocator Misses => ItemsOf("Procuraram e não acharam");

    /// <summary>O valor ligado a este nome, na lista de nomes e valores.</summary>
    public ILocator ValueOf(string name) => Page.Locator("dt")
        .Filter(new() { HasTextRegex = new Regex($@"^\s*{Regex.Escape(name)}\s*$", RegexOptions.None, TimeSpan.FromSeconds(1)) })
        .Locator("xpath=following-sibling::dd[1]");

    /// <summary>Quantos pixels a página passa da largura da janela.</summary>
    public Task<int> OverflowAsync() =>
        Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

    /// <summary>Em quantas colunas os números estão.</summary>
    public Task<int> ColumnsAsync() => Page.EvaluateAsync<int>(
        "() => new Set([...document.querySelectorAll('dl dt')].map(name => Math.round(name.getBoundingClientRect().left))).size");

    private ILocator ItemsOf(string section) => Page.Locator("section")
        .Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = section, Exact = true }) })
        .GetByRole(AriaRole.Listitem);
}
