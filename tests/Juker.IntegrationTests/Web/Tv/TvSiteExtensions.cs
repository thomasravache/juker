using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>O navegador da TV: abre <c>/tv</c>, manda o formulário e lê o que voltou.</summary>
internal static partial class TvSiteExtensions
{
    public const string ConnectHeading = "Conectar esta TV";

    private const string Credit = "Vídeos do YouTube";

    public static Task<HttpResponseMessage> OpenTvAsync(this HttpClient browser) =>
        browser.GetAsync(new Uri("/tv", UriKind.Relative), TestContext.Current.CancellationToken);

    /// <summary>Manda o formulário da conexão, como o navegador: do próprio site.</summary>
    public static Task<HttpResponseMessage> EnterAsync(this HttpClient browser, string userName, string password) =>
        browser.EnterUntilAsync(userName, password, TestContext.Current.CancellationToken);

    /// <summary>O mesmo, por alguém que pode fechar a página no meio.</summary>
    public static async Task<HttpResponseMessage> EnterUntilAsync(
        this HttpClient browser, string userName, string password, CancellationToken cancellationToken)
    {
        using var form = new FormUrlEncodedContent([KeyValuePair.Create("usuario", userName), KeyValuePair.Create("senha", password)]);
        return await browser.PostAsync(new Uri("/tv/entrar", UriKind.Relative), form, cancellationToken);
    }

    /// <summary>200 com a página da conexão, e não a tela.</summary>
    public static async Task ShouldAskToConnectAsync(this HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.ReadPageAsync();
        PageContent.HeadingsOf(page).Should().Equal(ConnectHeading);
        page.Should().Contain("<form").And.NotContain(Credit);
    }

    /// <summary>200 com a tela conectada, e não a conexão.</summary>
    public static async Task ShouldBeTheScreenAsync(this HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.ReadPageAsync();
        page.Should().Contain(Credit).And.Contain("data-player").And.NotContain(ConnectHeading).And.NotContain("<form");
    }

    /// <summary>Só este texto, sem formulário nem script.</summary>
    public static async Task ShouldOnlySayAsync(this HttpResponseMessage response, HttpStatusCode status, string text)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        var page = await response.ReadPageAsync();
        page.Should().NotContainAny("<form", "<input", "<button", "<script");
        var main = MainBlock().Match(page).Groups["content"].Value;
        Spaces().Replace(Tag().Replace(main, string.Empty), " ").Trim().Should().Be(text);
    }

    /// <summary>A conexão de novo, com o texto do erro num aviso, o usuário no campo, a senha vazia e nenhum cookie.</summary>
    public static async Task ShouldRefuseAsync(this HttpResponseMessage response, HttpStatusCode status, string text, string userName)
    {
        response.StatusCode.Should().Be(status);
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        var page = await response.ReadPageAsync();
        PageContent.HeadingsOf(page).Should().Equal(ConnectHeading);
        var alert = Alert().Matches(page).Should().ContainSingle().Subject;
        Tag().Replace(alert.Groups["content"].Value, string.Empty).Trim().Should().Be(text);
        var inputs = Input().Matches(page).Select(match => match.Value).ToList();
        inputs.Should().ContainSingle(input => input.Contains("name=\"usuario\"", StringComparison.Ordinal))
            .Which.Should().MatchRegex(userName.Length > 0 ? $"\\bvalue=\"{Regex.Escape(userName)}\"" : "^(?!.*\\bvalue=\"[^\"])");
        inputs.Should().ContainSingle(input => input.Contains("name=\"senha\"", StringComparison.Ordinal))
            .Which.Should().NotMatchRegex("\\bvalue=\"[^\"]");
    }

    /// <summary>Os cookies que a resposta grava ou apaga.</summary>
    public static IReadOnlyList<SetCookieHeaderValue> SetCookies(this HttpResponseMessage response) =>
        response.Headers.TryGetValues(HeaderNames.SetCookie, out var values) ? [.. SetCookieHeaderValue.ParseList([.. values])] : [];

    [GeneratedRegex("<main[^>]*>(?<content>.*?)</main>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MainBlock();

    [GeneratedRegex("<div[^>]*role=\"alert\"[^>]*>(?<content>.*?)</div>\\s*</div>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Alert();

    [GeneratedRegex("<input\\b[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Input();

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Spaces();
}
