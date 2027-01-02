namespace Juker.CiTests.Pilot;

/// <summary>Lê o <c>docs/piloto/teste-da-tv.md</c>, que uma pessoa preenche, e diz o que falta ou está errado (SPEC-0043).</summary>
internal static class TvTestReport
{
    private const string GoOn = "Seguir com o YouTube";
    private const string Stop = "Parar e rever o ADR-0024";

    private static readonly string[] OpeningFields = ["Data:", "TV:", "Computador e versão do Chrome:", "Internet (cabo ou Wi-Fi):"];

    /// <summary>A resposta que aprova cada pergunta, da 1 à 6.</summary>
    private static readonly string[] ApprovingAnswers = ["sim", "não", "sim", "não", "sim", "sim"];

    /// <summary>
    /// Os problemas do documento, na ordem dele; vazio quando está pronto. Cada parte errada gera um problema só, em
    /// português simples, que a cita como está escrita no documento: <c>Data:</c> e as outras linhas do começo,
    /// <c>pergunta 3</c> com <c>Resposta:</c> ou <c>Medida</c>, ou <c>Decisão</c>.
    /// </summary>
    public static IReadOnlyList<string> Problems(string markdown)
    {
        // O Trim também tira o \r do fim de linha do Windows
        var lines = markdown.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        var problems = new List<string>();

        var opening = lines.TakeWhile(line => !IsHeading(line)).ToList();
        problems.AddRange(OpeningFields
            .Where(field => ValueOf(opening, $"- {field}").Length == 0)
            .Select(field => $"{field} falta preencher."));

        var failed = new List<string>();
        for (var number = 1; number <= ApprovingAnswers.Length; number++)
        {
            var question = $"pergunta {number}";
            var heading = $"## {number}.";
            var times = lines.Count(line => line.StartsWith(heading, StringComparison.Ordinal));
            if (times != 1)
            {
                problems.Add(times == 0 ? $"{question}: não está no documento." : $"{question}: aparece mais de uma vez; deixe só uma.");
                continue;
            }

            var section = lines.SkipWhile(line => !line.StartsWith(heading, StringComparison.Ordinal))
                .Skip(1)
                .TakeWhile(line => !IsHeading(line))
                .ToList();
            var answer = ValueOf(section, "Resposta:");
            if (section.Count(line => line.StartsWith("Resposta:", StringComparison.Ordinal)) > 1)
            {
                problems.Add($"{question}: tem mais de uma linha \"Resposta:\"; deixe só uma.");
            }
            else if (answer is not ("sim" or "não"))
            {
                problems.Add($"{question}: depois de \"Resposta:\" escreva só sim ou não.");
            }
            else if (!string.Equals(answer, ApprovingAnswers[number - 1], StringComparison.Ordinal))
            {
                failed.Add(question);
            }

            if (ValueOf(section, "Medida").Length == 0)
            {
                problems.Add($"{question}: falta preencher a linha \"Medida\".");
            }
        }

        var decision = lines.LastOrDefault();
        if (decision is not (GoOn or Stop))
        {
            problems.Add($"Decisão: a última linha precisa ser só \"{GoOn}\" ou \"{Stop}\".");
        }
        else if (decision is GoOn && failed.Count > 0)
        {
            problems.Add($"Decisão: \"{GoOn}\" não vale com resposta que reprova ({string.Join(", ", failed)}).");
        }

        return problems;
    }

    private static bool IsHeading(string line) => line.StartsWith("## ", StringComparison.Ordinal);

    /// <summary>O texto depois dos dois-pontos na linha que começa com <paramref name="start"/>; vazio se falta a linha ou os dois-pontos.</summary>
    private static string ValueOf(List<string> lines, string start)
    {
        var line = lines.Find(candidate => candidate.StartsWith(start, StringComparison.Ordinal)) ?? string.Empty;
        var colon = line.IndexOf(':', StringComparison.Ordinal);
        return colon < 0 ? string.Empty : line[(colon + 1)..].Trim();
    }
}
