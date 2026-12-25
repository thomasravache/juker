using AwesomeAssertions;
using Xunit;

namespace Juker.ArchitectureTests.DesignTokens;

[Trait("Category", "Unit")]
public sealed class DesignTokenPolicyTests
{
    // Violações esperadas nos fixtures (arquivo, linha). Bad.razor linha 11 (href="#add") é âncora, não cor.
    private static readonly (string File, int Line)[] ExpectedViolations =
    [
        ("Bad.razor", 3),      // style="color: #ff007a"
        ("Bad.razor", 4),      // bg-[#fff]
        ("Bad.razor", 5),      // font-family
        ("Bad.razor", 6),      // fill="#ff007a" (atributo entre aspas duplas)
        ("Bad.razor", 7),      // stroke='#fff' (atributo entre aspas simples)
        ("Bad.razor", 8),      // parâmetro de componente Color="#ff007a"
        ("Bad.razor", 9),      // rgb(
        ("Bad.razor", 10),     // hsl(
        ("Bad.css", 3),        // color: #ff007a
        ("Bad.css", 4),        // font-family
        ("Bad.razor.css", 3),  // rgb(
        ("Bad.razor.css", 4),  // font-family
    ];

    private static readonly (string File, int Line)[] GluedColors =
    [
        ("Glued.razor", 2),    // shadow-[0_0_20px_#ff4b89]
        ("Glued.razor", 3),    // drop-shadow-[0_0_12px_rgba(255,75,137,0.4)]
        ("Glued.css", 3),      // box-shadow: 0 0 10px #ff4b89
        ("Glued.css", 7),      // box-shadow:0 0 0 1px#ff4b89
    ];

    private static readonly string TokensFile = RepositoryPaths.Combine("src", "Web", "Juker.Web", "wwwroot", "css", "juker.css");

    // Seção 6 da SPEC-0007.
    private static readonly string[] Tokens =
    [
        "--color-bg: #131317;",
        "--color-surface-1: #1b1b1f;",
        "--color-surface-2: #1f1f23;",
        "--color-surface-3: #2a292e;",
        "--color-surface-4: #353439;",
        "--color-text: #e5e1e7;",
        "--color-text-soft: #e2bdc4;",
        "--color-primary-soft: #ffb1c3;",
        "--color-primary: #ff4b89;",
        "--color-on-primary: #590027;",
        "--color-amber-soft: #ffd795;",
        "--color-amber: #fbb400;",
        "--color-green: #00e475;",
        "--color-error: #ffb4ab;",
        "--color-error-bg: #93000a;",
        "--font-title: \"Oswald\", sans-serif;",
        "--font-text: \"Inter\", sans-serif;",
    ];

    [Fact]
    [Trait("Spec", "SPEC-0003:UT-02")]
    [Trait("Spec", "SPEC-0007:CH-01")]
    public void Politica_aponta_exatamente_as_violacoes_dos_fixtures_e_ignora_o_arquivo_de_tokens()
    {
        // Dado os fixtures Bad.razor, Bad.css e Bad.razor.css (cores literais, valor arbitrário, font-family,
        // atributos entre aspas e parâmetro de componente), uma âncora href="#add" e o theme.css (com cores)
        var fixtures = RepositoryPaths.Combine("tests", "Juker.ArchitectureTests", "Fixtures", "DesignTokens");
        var theme = Path.Combine(fixtures, "theme.css");
        foreach (var file in ExpectedViolations.Select(expected => expected.File).Distinct(StringComparer.Ordinal).Append("theme.css"))
        {
            File.Exists(Path.Combine(fixtures, file)).Should().BeTrue($"o fixture {file} deve existir");
        }

        // Quando a política varre os fixtures, com o theme.css como arquivo de tokens
        var violations = DesignTokenPolicy.Scan(fixtures, theme);

        // Então aponta exatamente essas linhas (nem o href="#add" nem o theme.css)
        violations
            .Select(violation => (File: Path.GetRelativePath(fixtures, violation.File), violation.Line))
            .Distinct()
            .Should().BeEquivalentTo(ExpectedViolations);
        violations.Should().OnlyContain(violation => !string.IsNullOrWhiteSpace(violation.Match));
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-05")]
    public void Politica_acusa_cor_colada_em_outro_texto_e_aceita_ancora_entidade_e_variavel()
    {
        // Dado os exemplos com cor em sombra e com href="#add", &#169; e var(--color-primary)
        var fixtures = RepositoryPaths.Combine("tests", "Juker.ArchitectureTests", "Fixtures", "GluedColors");

        // Quando a política varre
        var violations = DesignTokenPolicy.Scan(fixtures, Path.Combine(fixtures, "juker.css"));

        // Então acusa as quatro sombras, e só elas
        violations
            .Select(violation => (File: Path.GetRelativePath(fixtures, violation.File), violation.Line))
            .Distinct()
            .Should().BeEquivalentTo(GluedColors);
    }

    [Fact]
    [Trait("Spec", "SPEC-0003:UT-02")]
    [Trait("Spec", "SPEC-0007:UT-05")]
    public void Arquivos_de_UI_reais_da_solucao_respeitam_a_politica()
    {
        // Dado os arquivos de UI da solução, com o juker.css como arquivo de tokens
        File.Exists(TokensFile).Should().BeTrue("{0} é o arquivo de tokens", TokensFile);

        // Quando a política varre, então não há violações
        var violations = DesignTokenPolicy.Scan(RepositoryPaths.Combine("src"), TokensFile);
        violations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-05")]
    public void Arquivo_de_tokens_tem_os_nomes_e_os_valores_do_contrato()
    {
        File.Exists(TokensFile).Should().BeTrue("{0} é o arquivo de tokens", TokensFile);

        File.ReadAllText(TokensFile).Should().ContainAll(Tokens);
    }
}
