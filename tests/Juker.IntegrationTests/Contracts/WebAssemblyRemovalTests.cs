using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>As telas são desenhadas no servidor (ADR-0020): nada do WebAssembly fica na solução.</summary>
[Trait("Category", "Integration")]
public sealed class WebAssemblyRemovalTests(PostgresFixture db)
{
    private static readonly string[] Removed = ["Juker.Web.Client", "Microsoft.AspNetCore.Components.WebAssembly"];

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-02")]
    public async Task Nada_cita_o_WebAssembly_e_o_host_sobe()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o Juker.slnx, os .csproj de src/ e tests/ e o Directory.Packages.props
        var projects = RepositoryPaths.SourceFiles("src", "*.csproj")
            .Concat(RepositoryPaths.SourceFiles("tests", "*.csproj"))
            .ToList();
        projects.Should().NotBeEmpty();
        string[] files = [RepositoryPaths.Combine("Juker.slnx"), RepositoryPaths.Combine("Directory.Packages.props"), .. projects];

        // Quando lidos, então nenhum cita o projeto nem o pacote do WebAssembly
        var mentions = files
            .SelectMany(file => Removed
                .Where(name => File.ReadAllText(file).Contains(name, StringComparison.Ordinal))
                .Select(name => $"{Path.GetRelativePath(RepositoryPaths.Root, file)}: {name}"))
            .ToList();
        mentions.Should().BeEmpty("o ADR-0020 dispensa o WebAssembly");

        // E o host sobe com o Postgres do TestKit
        await using var factory = new JukerApiFactory(db);
        using var client = factory.CreateClient();
        using var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), cancellationToken);
        ready.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
