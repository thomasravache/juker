using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Harness;

[Trait("Category", "Integration")]
public sealed class TemplateDatabaseMigrationTests
{
    private const string FixtureAssembly = "Juker.IntegrationTests.CleanMigration";

    // Tabela criada pela única migration do fixture (CreateGadgets), no schema do GadgetsDbContext.
    private const string MigratedTable = "clean_migration.gadgets";

    private static readonly string FixtureProject =
        RepositoryPaths.Combine("tests", "Juker.IntegrationTests", "Fixtures", "CleanMigration", "CleanMigration.csproj");

    [Fact(Timeout = 600_000)]
    [Trait("Spec", "SPEC-0027:IT-01")]
    [Trait("Spec", "SPEC-0031:IT-04")]
    public async Task Migration_sem_edicao_compila_passa_no_formato_e_a_tabela_chega_ao_banco_clonado()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var workspace = Directory.CreateTempSubdirectory("juker-0027-it01-");
        try
        {
            // Dado um DbContext de fixture com a migration como o `dotnet ef migrations add` a criou, sem edição, num
            // processo próprio (o juker_template desta suíte continua só com os módulos reais, SPEC-0003:IT-04)
            var artifacts = Path.Combine(workspace.FullName, "artifacts");
            var build = await DotnetCli.RunAsync(
                ["build", FixtureProject, "-c", "Release", "--artifacts-path", artifacts],
                cancellationToken);
            build.ExitCode.Should().Be(0, "o fixture deve compilar. Saída:\n{0}", build.Output);
            var executable = Directory.EnumerateFiles(artifacts, FixtureAssembly + ".dll", SearchOption.AllDirectories)
                .Single(path => path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

            // E o formato não aponta nenhum arquivo de Migrations (saída do restore fora do repositório)
            var format = await DotnetWithEnvironment.RunAsync(
                ["format", FixtureProject, "--verify-no-changes"],
                new Dictionary<string, string>(StringComparer.Ordinal) { ["ArtifactsPath"] = Path.Combine(workspace.FullName, "format") },
                cancellationToken);
            format.ExitCode.Should().Be(0, "a migration passa no formato sem edição. Saída:\n{0}", format.Output);

            // Quando a PostgresFixture prepara o juker_template (TemplateDatabase) e clona o banco de uma classe
            var tablesFile = Path.Combine(workspace.FullName, "tables.txt");
            var run = await DotnetCli.RunAsync([executable, tablesFile], cancellationToken);
            run.ExitCode.Should().Be(0, "o fixture deve preparar o modelo e clonar o banco. Saída:\n{0}", run.Output);

            // Então o banco clonado contém a tabela criada pela migration
            var tables = await File.ReadAllLinesAsync(tablesFile, cancellationToken);
            tables.Should().Contain(MigratedTable, "a migration do DbContext deve ser aplicada no juker_template e chegar ao clone");
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
