using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Host;

[Trait("Category", "Integration")]
public sealed partial class ProgramSlotsTests
{
    private const string PrepareDatabase = "await app.PrepareDatabaseAsync()";
    private const string UseSecurity = "app.UseJukerSecurity()";

    // Na ordem da tabela da SPEC-0033 (seção 6), com o que já existia no meio. Sem o fim da linha, para aceitar o
    // ConfigureAwait que o analisador pede.
    private static readonly string[] CallsInOrder =
    [
        "builder.Services.AddJukerModules(builder.Configuration)",
        "builder.AddJukerSecurity()",
        "builder.Build()",
        "AdminCli.IsRequested(args)",
        "return await AdminCli.RunAsync(app, args)",
        PrepareDatabase,
        UseSecurity,
    ];

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-07")]
    public async Task Encaixes_do_Program_aparecem_uma_vez_cada_e_na_ordem()
    {
        // Dado o texto do Program.cs, sem os comentários
        var source = await File.ReadAllTextAsync(
            RepositoryPaths.Combine("src", "Juker.Host", "Program.cs"), TestContext.Current.CancellationToken);
        var program = LineComment().Replace(source, string.Empty);

        // Então cada chamada aparece uma vez
        CallsInOrder.Should().AllSatisfy(call => (program.Split(call, StringSplitOptions.None).Length - 1)
            .Should().Be(1, "{0} aparece uma vez no Program.cs", call));

        // E na ordem da tabela, com o comando de administração logo depois do Build
        CallsInOrder.Select(call => program.IndexOf(call, StringComparison.Ordinal)).Should().BeInAscendingOrder();
        AdminRightAfterBuild().IsMatch(program).Should().BeTrue("nada roda entre o Build e o AdminCli");

        // E o tratamento de erro fica entre a preparação do banco e a segurança, que vem antes de qualquer Map
        var prepareDatabase = program.IndexOf(PrepareDatabase, StringComparison.Ordinal);
        var security = program.IndexOf(UseSecurity, StringComparison.Ordinal);
        MiddlewareCall().IsMatch(program[prepareDatabase..security]).Should().BeTrue("o tratamento de erro vem antes da segurança");
        MapCall().IsMatch(program[..security]).Should().BeFalse("nenhuma rota é mapeada antes da segurança");
        MapCall().IsMatch(program[security..]).Should().BeTrue();
    }

    [GeneratedRegex(@"//.*$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LineComment();

    [GeneratedRegex(@"builder\.Build\(\);\s*if \(AdminCli\.IsRequested\(args\)\)\s*\{?\s*return await AdminCli\.RunAsync\(app, args\)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AdminRightAfterBuild();

    [GeneratedRegex(@"\bapp\.Use\w+\(", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MiddlewareCall();

    [GeneratedRegex(@"\bapp\.Map\w+\(", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MapCall();
}
