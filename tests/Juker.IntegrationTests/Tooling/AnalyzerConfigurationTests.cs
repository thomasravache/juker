using System.Xml.Linq;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Tooling;

[Trait("Category", "Unit")]
public sealed class AnalyzerConfigurationTests
{
    [Fact]
    [Trait("Spec", "SPEC-0002:UT-03")]
    public void Supressoes_sao_justificadas_e_os_analisadores_estao_referenciados()
    {
        // Dado todos os arquivos .cs sob src/ e tests/
        var sources = RepositoryPaths.SourceFiles("src", "*.cs")
            .Concat(RepositoryPaths.SourceFiles("tests", "*.cs"))
            .ToList();
        sources.Should().NotBeEmpty();

        // Então todo #pragma warning disable vem com comentário de justificativa (mesma linha ou anterior)
        var unjustified = sources.SelectMany(PragmaJustification.Missing).ToList();
        unjustified.Should().BeEmpty("toda supressão precisa de um comentário com o motivo");

        // E o Directory.Build.props referencia o Meziantou e o BannedApiAnalyzers
        var buildProps = RepositoryPaths.Combine("Directory.Build.props");
        File.Exists(buildProps).Should().BeTrue("Directory.Build.props deve existir na raiz");
        var referenced = XDocument.Load(buildProps)
            .Descendants()
            .Where(element => element.Name.LocalName.EndsWith("PackageReference", StringComparison.Ordinal))
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>()
            .ToList();

        referenced.Should().Contain("Meziantou.Analyzer");
        referenced.Should().Contain("Microsoft.CodeAnalysis.BannedApiAnalyzers");
    }

    [Fact]
    [Trait("Spec", "SPEC-0031:UT-06")]
    public void Regra_do_pragma_ignora_so_os_arquivos_de_uma_pasta_Migrations()
    {
        // Dado a mesma supressão sem comentário num arquivo de Migrations e num arquivo com nome parecido
        var workspace = Directory.CreateTempSubdirectory("juker-0031-ut06-");
        try
        {
            string[] files =
            [
                Path.Combine(workspace.FullName, "Persistence", "Migrations", "20300101000000_Initial.Designer.cs"),
                Path.Combine(workspace.FullName, "Features", "MigrationsHelper.cs"),
            ];
            foreach (var file in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, "#pragma warning disable 612, 618\n");
            }

            // Quando a regra olha os dois, então reprova só o que está fora de Migrations
            files.SelectMany(PragmaJustification.Missing).Should().ContainSingle().Which.Should().EndWith("MigrationsHelper.cs:1");
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
