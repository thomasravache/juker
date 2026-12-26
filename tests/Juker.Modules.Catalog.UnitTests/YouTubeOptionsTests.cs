using AwesomeAssertions;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.Modules.Catalog.Infrastructure.YouTube;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class YouTubeOptionsTests
{
    [Fact]
    [Trait("Spec", "SPEC-0016:UT-05")]
    public void Sem_configuracao_vale_o_endereco_da_API_e_nao_ha_chave()
    {
        var options = Read([]);

        options.BaseUrl.Should().Be(new Uri("https://www.googleapis.com/youtube/v3/"));
        options.ApiKey.Should().BeNullOrEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Spec", "SPEC-0016:UT-05")]
    public void Endereco_em_branco_e_o_mesmo_que_sem_endereco(string baseUrl)
    {
        var options = Read(new Dictionary<string, string?>(StringComparer.Ordinal) { ["YouTube:BaseUrl"] = baseUrl });

        options.BaseUrl.Should().Be(new Uri("https://www.googleapis.com/youtube/v3/"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:UT-05")]
    public void O_que_esta_configurado_vale()
    {
        var options = Read(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["YouTube:ApiKey"] = "chave-de-teste",
            ["YouTube:BaseUrl"] = "http://127.0.0.1:1/youtube/v3/",
        });

        options.BaseUrl.Should().Be(new Uri("http://127.0.0.1:1/youtube/v3/"));
        options.ApiKey.Should().Be("chave-de-teste");
    }

    private static YouTubeOptions Read(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var services = new ServiceCollection().AddVideoLists(configuration).BuildServiceProvider();
        return services.GetRequiredService<IOptions<YouTubeOptions>>().Value;
    }
}
