namespace Juker.CiTests.Publishing;

/// <summary>O registro do <c>publicar.yml</c> como o GitHub o mostra: com o texto do próprio passo antes do que ele escreveu.</summary>
internal static class WorkflowLog
{
    /// <summary>O passo ecoado, com as frases da tabela que ele conhece, e depois as linhas dele.</summary>
    public static IReadOnlyList<string> Of(params string[] lines) =>
    [
        "##[group]Run frases=(",
        "\e[36;1mfrases=(\e[0m",
        "\e[36;1m  \"Nenhuma versão ficou pronta. Entre no servidor.\"\e[0m",
        "\e[36;1m  \"Pedido recusado.\"\e[0m",
        "\e[36;1m)\e[0m",
        "\e[36;1mecho \"resposta: $frase\"\e[0m",
        "\e[36;1mecho \"resposta: Nenhuma versão ficou pronta. Entre no servidor.\"\e[0m",
        "shell: /usr/bin/bash --noprofile --norc -e -o pipefail {0}",
        "##[endgroup]",
        .. lines,
    ];

    /// <summary>O registro de quem recebeu só esta frase do servidor.</summary>
    public static IReadOnlyList<string> Answer(string sentence) => Of($"resposta: {sentence}");
}
