using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Pilot;

/// <summary>
/// SPEC-0043:UT-01 e IT-01 — o documento do teste na TV só está pronto com tudo respondido e uma das duas decisões na
/// última linha. O IT-01 lê o documento de verdade: fica vermelho até a pessoa fazer o teste na TV do bar.
/// </summary>
[Trait("Category", "Unit")]
public sealed class TvTestReportTests
{
    private const string GoOn = "Seguir com o YouTube";
    private const string Stop = "Parar e rever o ADR-0024";

    /// <summary>Exemplo inventado, sem a decisão. As medidas são diferentes entre si: cada troca acha uma pergunta só.</summary>
    private const string Answers = """
        # Teste do YouTube na TV do bar
        - Data: 20/01/2027
        - TV: TV de exemplo, 50 polegadas
        - Computador e versão do Chrome: computador de exemplo, Chrome 140
        - Internet (cabo ou Wi-Fi): cabo

        ## 1. Toca com som sozinho?
        Aprova com "sim": o som sai na TV sem clique, em até 15 s, com o computador recém-ligado.
        Resposta: sim
        Medida (segundos até o som): 8

        ## 2. Apareceu propaganda com a conta Premium?
        Aprova com "não": nenhuma nas rodadas premium e contínua.
        Resposta: não
        Medida (propagandas em cada rodada): controle 3, premium 0, contínua 0

        ## 3. A conta chegou ao player?
        Aprova com "sim": logged_in igual a 1 na rodada premium, e a marca Premium no youtube.com do mesmo perfil.
        Resposta: sim
        Medida (valor de logged_in): 1

        ## 4. Algum vídeo que devia tocar foi recusado?
        Aprova com "não": os 12 permitidos tocam, o 9Lxm0iSnKNc é pulado em até 5 s e não há erro 153.
        Resposta: não
        Medida (quantos tocaram e os erros): 12 tocaram, um erro 150

        ## 5. A troca de música é limpa?
        Aprova com "sim": sem propaganda, aviso ou tela de sugestões entre duas músicas.
        Resposta: sim
        Medida (trocas mais lentas que 5 s): nenhuma

        ## 6. Tocou 1 h sem travar?
        Aprova com "sim": no máximo 1 travada de 3 s ou mais na contínua, e nenhuma acima de 10 s.
        Resposta: sim
        Medida (travadas e a maior delas): uma, de 4 s

        ## Observações
        A imagem ficou boa de longe.

        ## Decisão
        Escreva na linha de baixo só uma das duas frases: Seguir com o YouTube, ou Parar e rever o ADR-0024.
        """;

    /// <summary>Trecho do exemplo, o que entra no lugar e o que o problema tem de citar.</summary>
    public static readonly TheoryData<string, string, string[]> WrongParts = new()
    {
        { "- Data: 20/01/2027", "- Data:", ["Data:"] },
        { "Resposta: sim\nMedida (valor de logged_in)", "Resposta:\nMedida (valor de logged_in)", ["pergunta 3", "Resposta:"] },
        { "Resposta: não\nMedida (propagandas", "Resposta: talvez\nMedida (propagandas", ["pergunta 2", "Resposta:"] },
        { "a maior delas): uma, de 4 s", "a maior delas):", ["pergunta 6", "Medida"] },
        { "Medida (segundos até o som): 8", "Medida (segundos até o som)", ["pergunta 1", "Medida"] },
        { "Resposta: sim\nMedida (valor de logged_in)", "Resposta: sim\nResposta: não\nMedida (valor de logged_in)", ["pergunta 3"] },
    };

    /// <summary>Cada pergunta com a resposta que aprova, a que reprova e o começo da medida dela.</summary>
    public static readonly TheoryData<int, string, string, string> Questions = new()
    {
        { 1, "sim", "não", "Medida (segundos" },
        { 2, "não", "sim", "Medida (propagandas" },
        { 3, "sim", "não", "Medida (valor" },
        { 4, "não", "sim", "Medida (quantos" },
        { 5, "sim", "não", "Medida (trocas" },
        { 6, "sim", "não", "Medida (travadas" },
    };

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Documento_com_as_seis_respostas_que_aprovam_e_a_decisao_de_seguir_nao_tem_problema()
    {
        TvTestReport.Problems(Document(Answers, GoOn)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Documento_salvo_no_Windows_com_espaco_no_fim_das_linhas_nao_tem_problema()
    {
        // Dado o mesmo documento preenchido, com fim de linha CRLF e um espaço sobrando em cada linha
        var document = Document(Answers, GoOn).Replace("\n", " \r\n", StringComparison.Ordinal);

        TvTestReport.Problems(document).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(WrongParts))]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Uma_parte_vazia_ou_invalida_e_apontada(string original, string changed, string[] cited)
    {
        // Dado o documento preenchido, com uma mudança só
        var answers = ReplaceOnce(Answers, original, changed);

        // Quando o leitor o confere, então aponta só a parte mudada
        ShouldPointOnlyTo(TvTestReport.Problems(Document(answers, GoOn)), cited);
    }

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Pergunta_apagada_e_apontada()
    {
        // Dado o documento sem a pergunta 5 inteira
        var start = Answers.IndexOf("## 5.", StringComparison.Ordinal);
        var end = Answers.IndexOf("## 6.", StringComparison.Ordinal);
        var answers = Answers.Remove(start, end - start);

        ShouldPointOnlyTo(TvTestReport.Problems(Document(answers, GoOn)), "pergunta 5");
    }

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Pergunta_que_aparece_duas_vezes_e_apontada()
    {
        // Dado o documento com a pergunta 5 repetida, a segunda vez com a resposta que reprova
        var start = Answers.IndexOf("## 5.", StringComparison.Ordinal);
        var end = Answers.IndexOf("## 6.", StringComparison.Ordinal);
        var repeated = ReplaceOnce(Answers[start..end], "Resposta: sim", "Resposta: não");
        var answers = Answers.Insert(end, repeated);

        ShouldPointOnlyTo(TvTestReport.Problems(Document(answers, GoOn)), "pergunta 5");
    }

    [Theory]
    [InlineData("Seguir")]
    [InlineData(GoOn + "\nFalta conferir o som do bar.")]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Ultima_linha_que_nao_e_uma_das_duas_decisoes_e_apontada(string ending)
    {
        ShouldPointOnlyTo(TvTestReport.Problems(Document(Answers, ending)), "Decisão");
    }

    [Theory]
    [MemberData(nameof(Questions))]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Resposta_que_reprova_so_vale_com_a_decisao_de_parar(int question, string approves, string fails, string measure)
    {
        // Dado o documento com uma resposta que reprova
        var answers = ReplaceOnce(Answers, $"Resposta: {approves}\n{measure}", $"Resposta: {fails}\n{measure}");

        // Então seguir não vale, e o problema diz qual pergunta impede
        ShouldPointOnlyTo(TvTestReport.Problems(Document(answers, GoOn)), "Decisão", $"pergunta {question}");

        // E parar vale
        TvTestReport.Problems(Document(answers, Stop)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-01")]
    public void Documento_em_branco_lista_tudo_o_que_falta()
    {
        // Dado o documento como a pessoa o recebe, sem nada depois dos dois-pontos e sem decisão
        var blank = string.Join('\n', Answers.Split('\n').Select(Blank));

        // Quando o leitor o confere
        var problems = TvTestReport.Problems(Document(blank, string.Empty));

        // Então cada linha a preencher tem o seu problema; a instrução da decisão, que cita as duas frases, não conta
        string[][] missing =
        [
            ["Data:"], ["TV:"], ["Computador e versão do Chrome:"], ["Internet (cabo ou Wi-Fi):"],
            .. Enumerable.Range(1, 6).SelectMany(question => new string[][]
            {
                [$"pergunta {question}", "Resposta:"],
                [$"pergunta {question}", "Medida"],
            }),
            ["Decisão"],
        ];
        problems.Should().HaveCount(missing.Length);
        foreach (var cited in missing)
        {
            problems.Should().ContainSingle(problem => Cites(problem, cited), "falta apontar {0}", string.Join(", ", cited));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0043:IT-01")]
    public void Teste_na_TV_do_bar_esta_respondido_e_decidido()
    {
        // Dado o documento como está no repositório
        var path = RepositoryPaths.Combine("docs", "piloto", "teste-da-tv.md");
        File.Exists(path).Should().BeTrue("o arquivo docs/piloto/teste-da-tv.md não existe");

        // Quando o leitor o confere
        var problems = TvTestReport.Problems(File.ReadAllText(path));

        // Então não falta nada: este teste fica vermelho até uma pessoa fazer o teste na TV
        string.Join('\n', problems).Should().BeEmpty(
            "uma pessoa precisa fazer o teste na TV do bar (tools/teste-tv/LEIA-ME.md) e preencher docs/piloto/teste-da-tv.md");
    }

    private static string Document(string answers, string decision) => $"{answers}\n{decision}\n";

    private static string Blank(string line) =>
        line.StartsWith("- ", StringComparison.Ordinal)
        || line.StartsWith("Resposta:", StringComparison.Ordinal)
        || line.StartsWith("Medida", StringComparison.Ordinal)
            ? line[..(line.IndexOf(':', StringComparison.Ordinal) + 1)]
            : line;

    private static string ReplaceOnce(string text, string original, string changed)
    {
        text.Split(original).Should().HaveCount(2, "o trecho '{0}' aparece uma vez só no exemplo", original);
        return text.Replace(original, changed, StringComparison.Ordinal);
    }

    private static void ShouldPointOnlyTo(IReadOnlyList<string> problems, params string[] cited)
    {
        problems.Should().ContainSingle();
        problems.Should().ContainSingle(problem => Cites(problem, cited), "o problema cita {0}", string.Join(", ", cited));
    }

    private static bool Cites(string problem, string[] cited) =>
        cited.All(part => problem.Contains(part, StringComparison.OrdinalIgnoreCase));
}
