using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O que a equipe faz na página Ajustes (SPEC-0040, seção 6).</summary>
internal static partial class SettingsSteps
{
    public const string Address = "/admin/ajustes";
    public const string BringBack = $"{Address}/voltar-a-tocar";
    public const string ChangePassword = $"{Address}/senha";
    public const string Disconnect = $"{Address}/tv/desconectar";

    /// <summary>O campo escondido com o resumo das regras que a página mostrou (SPEC-0050).</summary>
    public const string Seen = "visto";

    /// <summary>A caixa "Modo karaokê", que só vai no envio quando está marcada (SPEC-0055).</summary>
    public const string Karaoke = "karaoke";

    /// <summary>As 14 caixas de "Gêneros que o bar toca": cada uma marcada manda o gênero dela (SPEC-0057).</summary>
    public const string Genre = "genero";

    /// <summary>A caixa que aceita músicas do YouTube de qualquer gênero (SPEC-0057).</summary>
    public const string AnyGenre = "qualquerGenero";

    // Tem um símbolo que o Juker nunca sorteia: não é a senha de ninguém.
    public const string WrongPassword = "0000-0000-0000-0000";

    // Os campos da página com as regras com que o Bar do Rock nasce.
    private static readonly (string Name, object Value)[] Defaults =
    [
        ("nome", "Bar do Rock"), ("comandaDe", 1), ("comandaAte", 300), ("porComanda", 3), ("minutosMusica", 10), ("minutosRepetir", 60),
        ("votosTirar", 5), ("buscas", 5), (Karaoke, 1),
    ];

    // As caixas só vão no envio quando estão marcadas.
    private static readonly string[] Boxes = [Karaoke, Genre, AnyGenre];

    public static async Task<PanelPage> OpenSettingsAsync(this PanelClient panel) => (await panel.GetAsync(Address)).ShouldBeOk();

    /// <summary>Abre a página e salva as regras de nascença com estas mudanças; um campo a mais vai junto.</summary>
    public static async Task<PanelPage> SaveAsync(this PanelClient panel, params (string Name, object Value)[] changes) =>
        await panel.SaveFromAsync(
            await panel.OpenSettingsAsync(),
            [.. Defaults.ExceptBy(changes.Select(change => change.Name), field => field.Name, StringComparer.Ordinal), .. changes]);

    /// <summary>Abre a página e salva sem estes campos, como um formulário cortado.</summary>
    public static async Task<PanelPage> SaveWithoutAsync(this PanelClient panel, params string[] missing) =>
        await panel.SendAsync(
            Address,
            [.. Defaults.Where(field => !missing.Contains(field.Name, StringComparer.Ordinal)), (Seen, (await panel.OpenSettingsAsync()).ValueOf(Seen) ?? "")]);

    /// <summary>Troca estes campos numa página já aberta e a salva: os outros vão como ela os mostra, com o <c>visto</c> dela (SPEC-0050).</summary>
    public static Task<PanelPage> SaveFromAsync(this PanelClient panel, PanelPage page, params (string Name, object Value)[] changes) =>
        panel.SendAsync(Address, FormOf(page, changes));

    /// <summary>O formulário das regras como esta página o mandaria, depois destas mudanças.</summary>
    public static (string Name, object Value)[] FormOf(PanelPage page, params (string Name, object Value)[] changes)
    {
        var changed = changes.Select(change => change.Name).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. Defaults.Select(field => field.Name).Append(Seen).Except(Boxes, StringComparer.Ordinal).Except(changed, StringComparer.Ordinal)
                .Select(name => (name, (object)(page.ValueOf(name) ?? ""))),
            .. Boxes.Except(changed, StringComparer.Ordinal).SelectMany(name => page.CheckedIn(name).Select(value => (name, (object)value))),
            .. changes,
        ];
    }

    /// <summary>O mesmo formulário com a caixa "Modo karaokê" desmarcada: o navegador não manda o campo.</summary>
    public static (string Name, object Value)[] WithoutKaraoke(PanelPage page, params (string Name, object Value)[] changes) =>
        [.. FormOf(page, changes).Where(field => field.Name is not Karaoke)];

    /// <summary>O mesmo formulário com todos os gêneros, e a caixa do YouTube de qualquer gênero, desmarcados.</summary>
    public static (string Name, object Value)[] WithoutGenres(PanelPage page, params (string Name, object Value)[] changes) =>
        [.. FormOf(page, changes).Where(field => field.Name is not (Genre or AnyGenre))];

    public static void ShouldBeSaved(this PanelPage page) => page.ShouldGoTo($"{Address}?feito=ajustes");

    /// <summary>422 com a página inteira, o aviso no alto e, ligado a cada campo errado, o texto dele. Nenhum outro campo é marcado.</summary>
    public static PanelPage ShouldMark(this PanelPage page, params (string Field, string Message)[] errors)
    {
        page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        page.Alerts().Should().Equal("Confira os campos marcados.");
        page.Text.IndexOf("Confira os campos marcados.", StringComparison.Ordinal)
            .Should().BeLessThan(page.Text.IndexOf("Nome do bar", StringComparison.Ordinal));
        page.Html.Should().Contain("</html>");
        foreach (var (field, message) in errors)
        {
            page.DescriptionOf(field).Should().Contain(message, "é o erro de {0}", field);
        }

        // A faixa é um erro só: marcar também o segundo número dela é escolha da página.
        page.InvalidFields().Where(field => field is not "comandaAte" || !page.InvalidFields().Contains("comandaDe", StringComparer.Ordinal))
            .Should().BeEquivalentTo(errors.Select(error => error.Field));
        return page;
    }

    /// <summary>A troca foi recusada com este texto, e a página não traz senha nenhuma.</summary>
    public static void ShouldRefusePassword(this PanelPage page, HttpStatusCode status, string message)
    {
        page.Status.Should().Be(status);
        page.Text.Contains(message, StringComparison.Ordinal).Should().BeTrue("a página diz \"{0}\"", message);
        (page.ValueOf("atual") is "").Should().BeTrue("o campo volta vazio");
        page.Text.Contains("Sua senha nova", StringComparison.Ordinal).Should().BeFalse("a senha não mudou");
    }

    /// <summary>A troca deu certo: 200 com a senha nova, que é devolvida sem aparecer em mensagem de falha.</summary>
    public static string ShouldShowNewPassword(this PanelPage page)
    {
        page.Status.Should().Be(HttpStatusCode.OK);
        var shown = NewPassword().Match(page.Text);
        shown.Success.Should().BeTrue("a página mostra a senha nova, no formato do comando staff, com o aviso para anotar");
        page.Text.Contains("Os outros aparelhos com o seu usuário saíram do painel.", StringComparison.Ordinal).Should().BeTrue("a página avisa");
        return shown.Groups["password"].Value;
    }

    // A senha pode estar numa marca só dela: aí o texto lido tem um espaço antes do ponto.
    [GeneratedRegex(
        @"Sua senha nova: (?<password>[a-hjkmnp-z2-9]{4}(-[a-hjkmnp-z2-9]{4}){3}) ?\. Anote agora: ela não aparece de novo\.",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex NewPassword();
}
