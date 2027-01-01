using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Uma resposta do painel, lida como a pessoa a vê.</summary>
internal sealed partial class PanelPage
{
    private PanelPage(HttpStatusCode status, string? location, string html)
    {
        Status = status;
        Location = location;
        Html = html;
    }

    public HttpStatusCode Status { get; }

    public string? Location { get; }

    /// <summary>O HTML como chegou.</summary>
    public string Html { get; }

    /// <summary>O que se lê, sem as perguntas, que nascem fechadas.</summary>
    public string Text => TextOf(Html);

    /// <summary>O texto de cada pedido da fila, na ordem.</summary>
    public IReadOnlyList<string> Rows => [.. Row().Matches(SectionHtml("Fila") ?? "").Select(row => TextOf(row.Value))];

    public static async Task<PanelPage> ReadAsync(HttpResponseMessage response) => new(
        response.StatusCode,
        response.Headers.Location?.OriginalString,
        await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>O texto da parte com este nome, ou nulo se ela não aparece.</summary>
    public string? Section(string name) => SectionHtml(name) is { } html ? TextOf(html) : null;

    /// <summary>Deu certo: 303 para este endereço.</summary>
    public void ShouldGoTo(string address)
    {
        Status.Should().Be(HttpStatusCode.SeeOther, "a ação dá certo. A página diz: {0}", Text);
        Location.Should().Be(address);
    }

    /// <summary>A regra recusou: 422 com a tela "Agora" inteira e o texto no alto.</summary>
    public PanelPage ShouldRefuse(string message)
    {
        Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        Alerts().Should().Equal(message);
        Text.IndexOf(message, StringComparison.Ordinal).Should().BeLessThan(Text.IndexOf("Código da TV", StringComparison.Ordinal));
        Html.Should().Contain("</html>").And.Contain("data-live=\"/admin/trecho\"");
        return this;
    }

    public PanelPage ShouldBeOk()
    {
        Status.Should().Be(HttpStatusCode.OK);
        return this;
    }

    /// <summary>O texto de cada erro anunciado.</summary>
    public IReadOnlyList<string> Alerts() => [.. Alert().Matches(Dialog().Replace(Html, "")).Select(alert => TextOf(alert.Value))];

    /// <summary>O <c>value</c> do campo com este nome: vazio se ele não traz nada, nulo se o campo não existe.</summary>
    public string? ValueOf(string field) => ValuesOf(field) is [var first, ..] ? first : null;

    /// <summary>Os valores de todos os campos com este nome, na ordem da página.</summary>
    public IReadOnlyList<string> ValuesOf(string field) => [.. InputsNamed(field).Select(ValueIn)];

    /// <summary>Se a caixa com este nome está marcada, ou nulo se a página não a tem.</summary>
    public bool? IsChecked(string field) => InputsNamed(field).SingleOrDefault() is { } box ? IsMarked(box) : null;

    /// <summary>Os valores das caixas com este nome que estão marcadas, na ordem da página.</summary>
    public IReadOnlyList<string> CheckedIn(string field) => [.. InputsNamed(field).Where(IsMarked).Select(ValueIn)];

    /// <summary>Os campos marcados como errados, na ordem da página.</summary>
    public IReadOnlyList<string> InvalidFields() =>
    [
        .. Input().Matches(Html)
            .Select(input => input.Value)
            .Where(input => input.Contains("aria-invalid=\"true\"", StringComparison.Ordinal))
            .Select(input => Name().Match(input).Groups["name"].Value),
    ];

    /// <summary>Os textos ligados ao campo por <c>aria-describedby</c>: a ajuda e o erro dele.</summary>
    public IReadOnlyList<string> DescriptionOf(string field) =>
    [
        .. DescribedBy().Match(InputsNamed(field).FirstOrDefault() ?? "").Groups["ids"].Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => TextOf(Paragraph().Matches(Html).Single(text => string.Equals(text.Groups["id"].Value, id, StringComparison.Ordinal)).Value)),
    ];

    private IEnumerable<string> InputsNamed(string field) => Input().Matches(Html)
        .Select(input => input.Value)
        .Where(input => input.Contains($"name=\"{field}\"", StringComparison.Ordinal));

    private static string ValueIn(string input) => WebUtility.HtmlDecode(Value().Match(input).Groups["value"].Value);

    private static bool IsMarked(string box) => Checked().IsMatch(QuotedValue().Replace(box, ""));

    private string? SectionHtml(string name) => Section().Matches(Dialog().Replace(Html, ""))
        .Select(section => section.Value)
        .SingleOrDefault(section => string.Equals(TextOf(Heading().Match(section).Value), name, StringComparison.Ordinal));

    // As marcas saem antes de as entidades virarem texto: o <script> de um título fica, porque é texto.
    private static string TextOf(string html) =>
        Spaces().Replace(WebUtility.HtmlDecode(Tag().Replace(Dialog().Replace(html, " "), " ")), " ").Trim();

    [GeneratedRegex("<dialog\\b.*?</dialog>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Dialog();

    [GeneratedRegex("<section\\b.*?</section>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Section();

    [GeneratedRegex("<h2\\b.*?</h2>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Heading();

    [GeneratedRegex("<li\\b.*?</li>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Row();

    // O Notice é um div com o ícone e outro div dentro, e o texto está nele.
    [GeneratedRegex("<(?<tag>\\w+)[^>]*\\brole=\"alert\".*?</\\k<tag>>", RegexOptions.Singleline | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Alert();

    [GeneratedRegex("<input\\b[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Input();

    [GeneratedRegex("\\bvalue=\"(?<value>[^\"]*)\"", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Value();

    [GeneratedRegex("\"[^\"]*\"", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex QuotedValue();

    [GeneratedRegex("\\schecked\\b", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Checked();

    [GeneratedRegex("\\bname=\"(?<name>[^\"]*)\"", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Name();

    [GeneratedRegex("\\baria-describedby=\"(?<ids>[^\"]*)\"", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex DescribedBy();

    [GeneratedRegex(
        "<p\\b[^>]*\\bid=\"(?<id>[^\"]*)\"[^>]*>.*?</p>",
        RegexOptions.Singleline | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Paragraph();

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Spaces();
}
