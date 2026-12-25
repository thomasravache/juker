using System.Net;
using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class OpenRoutesTests(PostgresFixture db)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/_diag/modules")]
    [Trait("Spec", "SPEC-0009:CH-01")]
    public async Task Saude_e_diagnostico_respondem_sem_sessao(string path)
    {
        // Dado o host em Testing, quando a rota é aberta sem sessão, então responde 200
        await using var factory = new JukerApiFactory(db);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
