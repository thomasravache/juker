using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Juker.TestKit;
using Juker.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web;

/// <summary>
/// Os arquivos de <c>wwwroot</c> pelo host do build. O corpo é comparado com o arquivo do repositório: fora de
/// <c>Development</c> e sem publicar, o ASP.NET sem o <c>UseStaticWebAssets</c> responde 200 com o corpo vazio.
/// </summary>
[Trait("Category", "Integration")]
public sealed class StaticFilesTests(PostgresFixture db)
{
    private const string MainStylesheet = "css/juker.css";

    // O que a seção 6 da SPEC-0007 põe em wwwroot.
    private static readonly string[] ContractFiles =
    [
        MainStylesheet, "css/guest.css", "css/admin.css", "css/tv.css", "favicon.svg",
        "fonts/inter-5.3.2.woff2", "fonts/oswald-5.3.1.woff2",
        "fonts/inter-LICENSE.txt", "fonts/oswald-LICENSE.txt", "fonts/lucide-LICENSE.txt",
    ];

    private static readonly string Root = RepositoryPaths.Combine("src", "Web", "Juker.Web", "wwwroot");

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-04")]
    public async Task Folha_de_estilo_da_pagina_tem_impressao_digital_o_conteudo_do_repositorio_e_um_ano_de_cache()
    {
        await using var factory = new JukerApiFactory(db);
        using var client = factory.CreateClient();

        // Dado a folha de estilo citada em /
        using var home = await GetAsync(client, "/");
        home.StatusCode.Should().Be(HttpStatusCode.OK);
        var address = PageContent.StylesheetsOf(await home.ReadPageAsync()).Should().ContainSingle().Subject;
        address.Should().MatchRegex(@"^/?css/juker\.[^./]+\.css$", "o endereço leva a impressão digital");

        // Quando ela é baixada
        using var response = await GetAsync(client, address);

        // Então é o arquivo do repositório, e o navegador a guarda por um ano
        await ShouldBeTheFileAsync(response, MainStylesheet);
        ShouldBeKeptForAYear(response, address);
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-04")]
    public async Task Cada_arquivo_responde_com_o_conteudo_do_repositorio_e_as_fontes_ficam_um_ano()
    {
        // Dado os arquivos de wwwroot, entre eles os do contrato
        var files = Directory.Exists(Root)
            ? Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'))
                .ToList()
            : [];
        files.Should().Contain(ContractFiles);

        await using var factory = new JukerApiFactory(db);
        using var client = factory.CreateClient();
        foreach (var file in files)
        {
            // Quando cada um é baixado, sem sessão, então o corpo é o do arquivo
            using var response = await GetAsync(client, $"/{file}");
            await ShouldBeTheFileAsync(response, file);

            // E a fonte, que tem a versão no nome, fica guardada como quem tem impressão digital
            if (file.EndsWith(".woff2", StringComparison.Ordinal))
            {
                ShouldBeKeptForAYear(response, file);
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-04")]
    public async Task Arquivo_que_nao_existe_da_404_e_o_AssetLinks_da_erro()
    {
        await using var factory = new JukerApiFactory(db);
        using var client = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var links = scope.ServiceProvider.GetService<AssetLinks>();

        // Dado que o que existe tem endereço, e ele abre
        links.Should().NotBeNull("o host registra o AssetLinks");
        using (var existing = await GetAsync(client, links[MainStylesheet]))
        {
            await ShouldBeTheFileAsync(existing, MainStylesheet);
        }

        // Então o que não existe é 404 para quem pede e erro para quem desenha
        using var missing = await GetAsync(client, "/css/nada.css");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var draw = () => links["css/nada.css"];
        draw.Should().Throw<Exception>();
    }

    private static async Task ShouldBeTheFileAsync(HttpResponseMessage response, string file)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, "{0} existe", file);
        var expected = await File.ReadAllBytesAsync(Path.Combine(Root, file), TestContext.Current.CancellationToken);
        expected.Should().NotBeEmpty("{0} tem conteúdo no repositório", file);
        var body = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        body.AsSpan().SequenceEqual(expected).Should().BeTrue(
            "o corpo de {0} é o do repositório ({1} bytes, e vieram {2})", file, expected.Length, body.Length);
    }

    private static void ShouldBeKeptForAYear(HttpResponseMessage response, string file)
    {
        var cache = response.Headers.CacheControl?.ToString() ?? string.Empty;
        cache.Should().Contain("max-age=31536000", "{0} fica um ano no navegador", file).And.Contain("immutable");
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path) =>
        client.GetAsync(new Uri(path, UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
}
