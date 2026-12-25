using AwesomeAssertions;
using Xunit;

namespace Juker.ArchitectureTests.ScreenCode;

[Trait("Category", "Unit")]
public sealed class ScreenCodePolicyTests
{
    private const string Web = "src/Web/Juker.Web/";
    private const string Host = "src/Juker.Host/Testing/";

    // Os arquivos com "Bad" no nome e os dois fora de lugar. Os outros exemplos só têm o que a regra aceita.
    private static readonly (string File, int Line)[] ExpectedViolations =
    [
        (Web + "Guest/Bad.razor", 2),            // @rendermode como diretiva
        (Web + "Guest/Bad.razor", 3),            // @rendermode como atributo
        (Web + "Guest/Bad.razor", 4),            // @onclick=
        (Web + "Guest/Bad.razor", 5),            // onclick=
        (Web + "Guest/Bad.razor", 6),            // atributo style
        (Web + "Guest/Bad.razor", 7),            // <style>
        (Web + "Guest/Bad.razor", 10),           // <script> sem src
        (Web + "Guest/Bad.razor", 11),           // <script type="module"> sem src
        (Web + "Guest/Bad.razor", 12),           // <AntiforgeryToken
        (Web + "Guest/Bad.razor", 13),           // blazor.web.js
        (Web + "Guest/Bad.razor", 14),           // MarkupString
        (Web + "Guest/Bad.razor", 15),           // data: depois de aspas
        (Web + "Guest/BadEndpoints.cs", 5),      // MarkupString
        (Web + "Guest/BadEndpoints.cs", 7),      // data: depois de aspas
        (Web + "wwwroot/js/bad.js", 2),          // insertAdjacentHTML
        (Web + "wwwroot/js/bad.js", 3),          // outerHTML
        (Web + "wwwroot/js/bad.js", 4),          // innerHTML
        (Web + "wwwroot/js/bad.js", 5),          // data: depois de aspas simples
        (Web + "wwwroot/js/bad.js", 6),          // youtube
        (Web + "wwwroot/js/bad.js", 7),          // YouTube
        (Web + "wwwroot/js/youtube.js", 1),      // youtube fora de js/tv/youtube.js
        (Web + "wwwroot/js/tv/live.js", 1),      // innerHTML fora de js/live.js
        (Web + "wwwroot/css/bad.css", 2),        // data: depois de (
        (Web + "wwwroot/css/bad.css", 5),        // data: depois de aspas
        (Host + "Bad.razor", 2),                 // .razor fora de src/Web também conta
    ];

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-04")]
    public void Regras_apontam_arquivo_e_linha_de_cada_item_proibido_e_aceitam_o_resto()
    {
        // Dado os arquivos de exemplo, com cada item proibido e com os usos parecidos que são permitidos
        var root = RepositoryPaths.Combine("tests", "Juker.ArchitectureTests", "Fixtures", "ScreenCode");

        // Quando as regras de texto rodam
        var violations = ScreenCodePolicy.Scan(root);

        // Então apontam exatamente essas linhas
        violations
            .Select(violation => (File: Path.GetRelativePath(root, violation.File).Replace('\\', '/'), violation.Line))
            .Distinct()
            .Should().BeEquivalentTo(ExpectedViolations);
        violations.Should().OnlyContain(violation => !string.IsNullOrWhiteSpace(violation.Match));
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-04")]
    public void Telas_da_solucao_nao_tem_nenhum_item_proibido()
    {
        // Dado os arquivos da solução, que já tem telas
        RepositoryPaths.SourceFiles(Path.Combine("src", "Web"), "*.razor").Should().NotBeEmpty();

        // Quando as regras de texto rodam, então não há violações
        ScreenCodePolicy.Scan(RepositoryPaths.Root).Should().BeEmpty();
    }
}
