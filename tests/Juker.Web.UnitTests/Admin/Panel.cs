using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using AwesomeAssertions;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Juker.Web.UnitTests.Admin;

/// <summary>
/// O HTML desenhado, lido como o navegador lê: quem o monta é o leitor de HTML do AngleSharp, que joga fora, por exemplo, um
/// formulário dentro de outro.
/// </summary>
internal sealed partial class Panel
{
    private readonly IDocument _document;

    private Panel(string html)
    {
        Html = html;
        _document = new HtmlParser().ParseDocument(html);
    }

    /// <summary>O HTML como saiu.</summary>
    public string Html { get; }

    /// <summary>O que se lê na tela, sem as perguntas, que nascem fechadas.</summary>
    public string Text => TextOf(_document.Body!);

    /// <summary>O nome de cada botão, sem os das perguntas, na ordem da tela.</summary>
    public IReadOnlyList<string> Buttons => ButtonsIn(_document.Body!);

    public static Panel Of<T>(IRenderedComponent<T> component)
        where T : IComponent => new(component.Markup);

    public IReadOnlyList<IElement> All(string selector) => [.. _document.QuerySelectorAll(selector)];

    /// <summary>A parte da tela com este nome no <c>h2</c>, ou nulo.</summary>
    public IElement? FindSection(string name) => _document.QuerySelectorAll("section")
        .SingleOrDefault(section => section.QuerySelector("h2") is { } heading && string.Equals(TextOf(heading), name, StringComparison.Ordinal));

    public IElement Section(string name)
    {
        var section = FindSection(name);
        section.Should().NotBeNull("a tela tem a parte {0}", name);
        return section;
    }

    /// <summary>O <c>li</c> de cada pedido que espera, na ordem.</summary>
    public IReadOnlyList<IElement> Waiting() => [.. Section("Fila").QuerySelectorAll("li")];

    /// <summary>O botão com este nome, que é um só na tela.</summary>
    public IElement Button(string name) => ButtonIn(_document.Body!, name);

    public static IElement ButtonIn(IElement part, string name) => FindButtons(part)
        .Should().ContainSingle(button => string.Equals(TextOf(button), name, StringComparison.Ordinal), "há um botão {0}", name).Subject;

    public static IReadOnlyList<string> ButtonsIn(IElement part) => [.. FindButtons(part).Select(TextOf)];

    /// <summary>Para onde o botão manda, e com que campos.</summary>
    public static (string Action, IReadOnlyDictionary<string, string> Fields) SendingOf(IElement button)
    {
        var form = FormOf(button);
        form.GetAttribute("method").Should().BeEquivalentTo("post");
        var fields = form.QuerySelectorAll("input[name]").Append(button).Where(field => field.HasAttribute("name"))
            .ToDictionary(field => field.GetAttribute("name")!, field => field.GetAttribute("value") ?? "", StringComparer.Ordinal);
        return (form.GetAttribute("action") ?? "", fields);
    }

    /// <summary>A pergunta que o botão abre, ou nulo se ele vale no primeiro toque.</summary>
    public IElement? QuestionOf(IElement button)
    {
        if (FormOf(button).GetAttribute("data-confirm") is not { } id)
        {
            return null;
        }

        var question = _document.GetElementById(id);
        question.Should().NotBeNull("o formulário aponta para uma pergunta que existe");
        question.LocalName.Should().Be("dialog");
        return question;
    }

    /// <summary>O que a pergunta diz, sem os botões.</summary>
    public static string QuestionText(IElement question)
    {
        var copy = (IElement)question.Clone();
        Remove(copy, "form");
        return Read(copy);
    }

    /// <summary>O texto de um pedaço da tela, sem as perguntas que estejam dentro dele.</summary>
    public static string TextOf(IElement element)
    {
        var copy = (IElement)element.Clone();
        Remove(copy, "dialog");
        return Read(copy);
    }

    private static IElement FormOf(IElement button)
    {
        var form = button.Closest("form");
        form.Should().NotBeNull("o botão {0} envia um formulário", TextOf(button));
        return form;
    }

    private static IEnumerable<IElement> FindButtons(IElement part) =>
        part.QuerySelectorAll("button, a.button").Where(button => button.Closest("dialog") is null);

    private static void Remove(IElement part, string selector)
    {
        foreach (var element in part.QuerySelectorAll(selector).ToList())
        {
            element.Remove();
        }
    }

    // Um bloco acaba onde o outro começa: sem o espaço, o fim de um parágrafo grudaria no começo do outro.
    private static string Read(IElement copy)
    {
        foreach (var block in copy.QuerySelectorAll("h1, h2, h3, p, div, li, section, form, button, label").ToList())
        {
            block.Before(copy.Owner!.CreateTextNode(" "));
            block.After(copy.Owner!.CreateTextNode(" "));
        }

        return Spaces().Replace(copy.TextContent, " ").Trim();
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Spaces();
}
