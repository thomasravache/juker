using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Uma resposta das telas do cliente, lida como a pessoa a vê.</summary>
internal sealed partial class GuestPage
{
    private GuestPage(HttpStatusCode status, string? location, string? cacheControl, IReadOnlyList<SetCookieHeaderValue> cookies, string html)
    {
        Status = status;
        Location = location;
        CacheControl = cacheControl;
        Cookies = cookies;
        Html = html;
    }

    public HttpStatusCode Status { get; }

    public string? Location { get; }

    /// <summary>O <c>Cache-Control</c> da resposta, ou nulo.</summary>
    public string? CacheControl { get; }

    /// <summary>Os cookies que a resposta grava ou apaga.</summary>
    public IReadOnlyList<SetCookieHeaderValue> Cookies { get; }

    /// <summary>O HTML como chegou.</summary>
    public string Html { get; }

    /// <summary>O que se lê, sem as perguntas, que nascem fechadas.</summary>
    public string Text => TextOf(Html);

    /// <summary>O texto de cada música da tela, na ordem. Os itens da navegação não contam.</summary>
    public IReadOnlyList<string> Songs => SongsIn(Html);

    /// <summary>O texto de cada botão de enviar, sem os das perguntas.</summary>
    public IReadOnlyList<string> Buttons => [.. Button().Matches(Dialog().Replace(Html, "")).Select(button => TextOf(button.Value))];

    /// <summary>O texto de cada erro anunciado.</summary>
    public IReadOnlyList<string> Alerts => [.. Alert().Matches(Dialog().Replace(Html, "")).Select(alert => TextOf(alert.Value))];

    public static async Task<GuestPage> ReadAsync(HttpResponseMessage response) => new(
        response.StatusCode,
        response.Headers.Location?.OriginalString,
        response.Headers.CacheControl?.ToString(),
        response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookies) ? [.. SetCookieHeaderValue.ParseList([.. cookies])] : [],
        await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>O texto da parte com este nome, ou nulo se ela não aparece.</summary>
    public string? Section(string name) => SectionHtml(name) is { } html ? TextOf(html) : null;

    /// <summary>O texto de cada música desta parte, na ordem.</summary>
    public IReadOnlyList<string> Rows(string section) => SongsIn(SectionHtml(section) ?? "");

    /// <summary>Os botões de voto desta música em "Próximas": o nome que o leitor de tela diz e se está apertado.</summary>
    public IReadOnlyList<(string Name, string? Pressed)> VotesOn(string title) =>
    [
        .. Button().Matches(NextHtml(title))
            .Select(button => (AttributeOf(button.Value, "aria-label") ?? TextOf(button.Value), AttributeOf(button.Value, "aria-pressed"))),
    ];

    /// <summary>O <c>id</c> e o saldo desta música em "Próximas", como a tela os escreve: "+1", "0" ou "−1".</summary>
    public (string? Id, string Score) ScoreOf(string title)
    {
        var row = NextHtml(title);
        return (AttributeOf(row[..(row.IndexOf('>', StringComparison.Ordinal) + 1)], "id"), Score().Match(TextOf(row)).Groups["score"].Value);
    }

    /// <summary>O <c>value</c> de cada campo com este nome, na ordem: vazio no que não traz nada.</summary>
    public IReadOnlyList<string> ValuesOf(string field) =>
    [
        .. Input().Matches(Html)
            .Select(input => input.Value)
            .Where(input => input.Contains($"name=\"{field}\"", StringComparison.Ordinal))
            .Select(input => WebUtility.HtmlDecode(Value().Match(input).Groups["value"].Value)),
    ];

    /// <summary>
    /// O texto que o <c>aria-describedby</c> do campo com este nome cita, ou nulo se ele não cita nada. Cada citado tem de existir.
    /// </summary>
    public string? DescriptionOf(string field)
    {
        var input = Input().Matches(Html).Select(input => input.Value)
            .Should().ContainSingle(input => AttributeOf(input, "name") == field, "a página tem um campo {0}", field).Subject;
        return AttributeOf(input, "aria-describedby") is { Length: > 0 } ids
            ? string.Join(' ', ids.Split(' ').Select(id => Paragraph().Matches(Html).Select(text => text.Value)
                .Where(text => string.Equals(AttributeOf(text[..(text.IndexOf('>', StringComparison.Ordinal) + 1)], "id"), id, StringComparison.Ordinal))
                .Should().ContainSingle("o campo cita {0}", id).Which).Select(TextOf))
            : null;
    }

    /// <summary>O que o formulário envia neste campo, sem JavaScript: só os ligados contam.</summary>
    public IReadOnlyList<string> SentIn(string field) =>
    [
        .. Input().Matches(Html)
            .Select(input => input.Value)
            .Where(input => string.Equals(AttributeOf(input, "name"), field, StringComparison.Ordinal))
            .Where(input => !input.Contains(" disabled", StringComparison.Ordinal))
            .Select(input => AttributeOf(input, "value") ?? ""),
    ];

    /// <summary>O endereço que o botão com este texto abre, sem JavaScript, pelo formulário GET que ele envia.</summary>
    public string AddressOpenedBy(string text)
    {
        var button = Button().Matches(Html).Single(button => string.Equals(TextOf(button.Value), text, StringComparison.Ordinal)).Value;
        AttributeOf(button, "type").Should().Be("submit");
        var id = AttributeOf(button, "form").Should().NotBeNull("o botão diz qual formulário envia").And.Subject;
        var form = Form().Matches(Html).Should().ContainSingle(form => AttributeOf(form.Value, "id") == id).Which.Value;
        AttributeOf(form, "method").Should().BeNull("sem method, o formulário é GET");
        return AttributeOf(form, "action").Should().NotBeNull().And.Subject;
    }

    /// <summary>O estado do botão de ligar e desligar com este nome: <c>true</c> ou <c>false</c>, como o leitor de tela o ouve.</summary>
    public string? SwitchState(string name) => AttributeOf(
        Button().Matches(Html).Select(button => button.Value)
            .Should().ContainSingle(button => AttributeOf(button, "role") == "switch" && TextOf(button).Contains(name, StringComparison.Ordinal)).Subject,
        "aria-checked");

    /// <summary>Para onde vai o formulário em que está o botão com este texto, e o que ele envia, sem JavaScript.</summary>
    public (string Action, (string Name, object Value)[] Fields) SendingOf(string text)
    {
        var form = FilledForm().Matches(Html).Select(form => form.Value)
            .Should().ContainSingle(form => Button().Matches(form).Any(button => TextOf(button.Value).Contains(text, StringComparison.Ordinal))).Subject;
        AttributeOf(form, "method").Should().BeEquivalentTo("post");
        var fields = Input().Matches(form).Concat(Button().Matches(form))
            .Select(field => (Name: AttributeOf(field.Value, "name"), Value: AttributeOf(field.Value, "value") ?? ""))
            .Where(field => field.Name is not null)
            .Select(field => (field.Name!, (object)field.Value));
        return (AttributeOf(form, "action").Should().NotBeNull().And.Subject, [.. fields]);
    }

    /// <summary>Para onde vai o link com este texto, ou nulo.</summary>
    public string? LinkTo(string text) => Link().Matches(Html)
        .Where(link => string.Equals(TextOf(link.Value), text, StringComparison.Ordinal))
        .Select(link => WebUtility.HtmlDecode(link.Groups["href"].Value))
        .FirstOrDefault();

    /// <summary>303 para este endereço, sem nada no corpo.</summary>
    public GuestPage ShouldGoTo(string address)
    {
        Status.Should().Be(HttpStatusCode.SeeOther, "a resposta leva a {0}. A página diz: {1}", address, Text);
        Location.Should().Be(address);
        Html.Should().BeEmpty();
        return this;
    }

    public GuestPage ShouldBeOk()
    {
        Status.Should().Be(HttpStatusCode.OK, "a página abre. Location: {0}", Location);
        return this;
    }

    /// <summary>A regra recusou o que a pessoa fez dentro do bar: 422 com a página inteira e só este erro.</summary>
    /// <remarks>A faixa que diz o mesmo texto não conta: quem confere que ele aparece uma vez só é o RequestsPausedTests.</remarks>
    public GuestPage ShouldRefuse(string message)
    {
        Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        Alerts.Distinct(StringComparer.Ordinal).Should().Equal(message);
        Html.Should().Contain("</html>");
        return this;
    }

    /// <summary>A entrada foi recusada: a tela Entrar com este texto, uma vez só.</summary>
    public GuestPage ShouldRefuseEntry(HttpStatusCode status, string message)
    {
        Status.Should().Be(status, "a página diz: {0}", Text);
        Text.Should().Contain("Você escolhe o som da noite");
        Text.Split(message).Should().HaveCount(2, "a tela diz por que recusou, uma vez. Ela diz: {0}", Text);
        return this;
    }

    // As marcas saem antes de as entidades virarem texto: o <script> de um título fica, porque é texto.
    private static string TextOf(string html) =>
        Spaces().Replace(WebUtility.HtmlDecode(Tag().Replace(Dialog().Replace(html, " "), " ")), " ").Trim();

    private static string? AttributeOf(string tag, string name) => Attribute().Matches(tag)
        .Where(attribute => string.Equals(attribute.Groups["name"].Value, name, StringComparison.Ordinal))
        .Select(attribute => WebUtility.HtmlDecode(attribute.Groups["value"].Value))
        .FirstOrDefault();

    private static List<string> SongsIn(string html) =>
        [.. Row().Matches(Dialog().Replace(html, "")).Where(row => row.Value.Contains("song-title", StringComparison.Ordinal)).Select(row => TextOf(row.Value))];

    private string NextHtml(string title) => Row().Matches(SectionHtml("Próximas") ?? "").Select(row => row.Value)
        .Should().ContainSingle(row => TextOf(row).Contains(title, StringComparison.Ordinal), "{0} espera na fila", title).Subject;

    private string? SectionHtml(string name) => Section().Matches(Dialog().Replace(Html, ""))
        .Select(section => section.Value)
        .SingleOrDefault(section => string.Equals(TextOf(Heading().Match(section).Value), name, StringComparison.Ordinal));

    [GeneratedRegex("<dialog\\b.*?</dialog>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Dialog();

    [GeneratedRegex("<section\\b.*?</section>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Section();

    [GeneratedRegex("<h2\\b.*?</h2>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Heading();

    [GeneratedRegex("<li\\b.*?</li>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Row();

    [GeneratedRegex("<button\\b.*?</button>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Button();

    [GeneratedRegex(
        "<a\\b[^>]*\\bhref=\"(?<href>[^\"]*)\"[^>]*>.*?</a>",
        RegexOptions.Singleline | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Link();

    // O Notice é um div com o ícone e outro div dentro, e o texto está nele.
    [GeneratedRegex(
        "<(?<tag>\\w+)[^>]*\\brole=\"alert\".*?</\\k<tag>>",
        RegexOptions.Singleline | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Alert();

    [GeneratedRegex("<p\\b.*?</p>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Paragraph();

    [GeneratedRegex("<input\\b[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Input();

    [GeneratedRegex("<form\\b[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Form();

    [GeneratedRegex("<form\\b.*?</form>", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex FilledForm();

    [GeneratedRegex(
        "\\s(?<name>[\\w-]+)=\"(?<value>[^\"]*)\"",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Attribute();

    [GeneratedRegex("\\bvalue=\"(?<value>[^\"]*)\"", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Value();

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Tag();

    [GeneratedRegex("Votos: ?(?<score>[+−]?\\d+)", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Score();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Spaces();
}
