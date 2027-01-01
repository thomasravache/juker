using System.Globalization;
using System.Text.RegularExpressions;

namespace Juker.CiTests.Workflows;

/// <summary>
/// As expressões do GitHub Actions (<c>${{ … }}</c> e <c>if:</c>), com as regras de comparação de lá: texto sem diferença de maiúscula, e
/// tipos diferentes comparados como número. O que não conhece vira erro: falta ensinar, não é defeito do workflow.
/// </summary>
/// <param name="contexts">O valor de cada contexto, como <c>secrets.NOME</c>. O que falta num contexto conhecido é vazio, como lá.</param>
/// <param name="failed">Se algum passo anterior falhou.</param>
internal sealed partial class WorkflowExpression(IReadOnlyDictionary<string, string> contexts, bool failed = false)
{
    private static readonly string[] Contexts = ["github", "inputs", "vars", "secrets", "env", "steps", "runner", "job"];

    private readonly Queue<string> _tokens = new();
    private bool _asksStatus;

    /// <summary>Um texto com as expressões trocadas pelo valor.</summary>
    public string Interpolate(string text) => Embedded().Replace(text, match => Text(Evaluate(match.Groups["body"].Value)));

    /// <summary>Um <c>if:</c>; sem nenhuma função de estado, ele só vale se nada falhou antes.</summary>
    public bool Condition(string? text)
    {
        if (text is null)
        {
            return !failed;
        }

        var whole = Embedded().Match(text);
        _asksStatus = false;
        var value = Truthy(Evaluate(whole.Success && whole.Length == text.Trim().Length ? whole.Groups["body"].Value : text));
        return value && (_asksStatus || !failed);
    }

    private object? Evaluate(string expression)
    {
        _tokens.Clear();
        var end = 0;
        foreach (var match in Token().EnumerateMatches(expression))
        {
            if (!string.IsNullOrWhiteSpace(expression[end..match.Index]))
            {
                throw Unknown(expression);
            }

            _tokens.Enqueue(expression.Substring(match.Index, match.Length));
            end = match.Index + match.Length;
        }

        var value = Or();
        return _tokens.Count == 0 && string.IsNullOrWhiteSpace(expression[end..]) ? value : throw Unknown(expression);
    }

    private object? Or()
    {
        var left = And();
        while (Accept("||"))
        {
            var right = And();
            left = Truthy(left) ? left : right;
        }

        return left;
    }

    private object? And()
    {
        var left = Comparison();
        while (Accept("&&"))
        {
            var right = Comparison();
            left = Truthy(left) ? right : left;
        }

        return left;
    }

    private object? Comparison()
    {
        var left = Unary();
        if (Accept("=="))
        {
            return AreEqual(left, Unary());
        }

        return Accept("!=") ? !AreEqual(left, Unary()) : left;
    }

    private object? Unary()
    {
        if (Accept("!"))
        {
            return !Truthy(Unary());
        }

        if (Accept("("))
        {
            var value = Or();
            return Accept(")") ? value : throw Unknown("( sem )");
        }

        var token = _tokens.Count > 0 ? _tokens.Dequeue() : throw Unknown("fim inesperado");
        if (token.StartsWith('\''))
        {
            return token[1..^1].Replace("''", "'", StringComparison.Ordinal);
        }

        if (Accept("("))
        {
            return Call(token);
        }

        return token switch
        {
            "true" => true,
            "false" => false,
            "null" => null,
            _ when char.IsDigit(token[0]) => double.Parse(token, CultureInfo.InvariantCulture),
            _ when Contexts.Contains(token.Split('.')[0], StringComparer.Ordinal) => contexts.GetValueOrDefault(token),
            _ => throw Unknown(token),
        };
    }

    private object? Call(string name)
    {
        List<object?> arguments = [];
        while (!Accept(")"))
        {
            arguments.Add(Or());
            _ = Accept(",");
        }

        _asksStatus |= name is "always" or "success" or "failure" or "cancelled";
        return name switch
        {
            "always" => true,
            "success" => !failed,
            "failure" => failed,
            "cancelled" => false,
            "contains" => Text(arguments[0]).Contains(Text(arguments[1]), StringComparison.OrdinalIgnoreCase),
            "startsWith" => Text(arguments[0]).StartsWith(Text(arguments[1]), StringComparison.OrdinalIgnoreCase),
            "endsWith" => Text(arguments[0]).EndsWith(Text(arguments[1]), StringComparison.OrdinalIgnoreCase),
            "format" => arguments.Skip(1).Index().Aggregate(
                Text(arguments[0]), (text, item) => text.Replace($"{{{item.Index}}}", Text(item.Item), StringComparison.Ordinal)),
            _ => throw Unknown(name),
        };
    }

    private bool Accept(string token)
    {
        if (_tokens.Count == 0 || !string.Equals(_tokens.Peek(), token, StringComparison.Ordinal))
        {
            return false;
        }

        _tokens.Dequeue();
        return true;
    }

    private static bool Truthy(object? value) => value switch
    {
        null => false,
        bool flag => flag,
        string text => text.Length > 0,
        double number => number != 0,
        _ => true,
    };

    private static bool AreEqual(object? left, object? right) =>
        left is string one && right is string other
            ? string.Equals(one, other, StringComparison.OrdinalIgnoreCase)
            : Number(left).Equals(Number(right)) && !double.IsNaN(Number(left));

    private static double Number(object? value) => value switch
    {
        null => 0,
        bool flag => flag ? 1 : 0,
        double number => number,
        string { Length: 0 } => 0,
        string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => number,
        _ => double.NaN,
    };

    private static string Text(object? value) => value switch
    {
        null => "",
        bool flag => flag ? "true" : "false",
        double number => number.ToString(CultureInfo.InvariantCulture),
        _ => (string)value,
    };

    private static InvalidOperationException Unknown(string what) => new($"O teste não conhece esta expressão do Actions: {what}");

    [GeneratedRegex(@"\$\{\{(?<body>.*?)\}\}", RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Embedded();

    [GeneratedRegex(@"'(?:[^']|'')*'|&&|\|\||==|!=|[!(),]|[A-Za-z0-9_][A-Za-z0-9_.-]*", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Token();
}
