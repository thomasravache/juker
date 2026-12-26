using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.Fakes;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Tooling;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Juker.IntegrationTests.Web.Live;

/// <summary>A página de exemplo do trecho ao vivo, <c>/_test/live</c>, sem navegador.</summary>
[Trait("Category", "Integration")]
public sealed partial class LiveSampleTests
{
    private const string E2EEnvironment = "E2E";
    private const string PagePath = "/_test/live";
    private const string FragmentPath = "/_test/live/trecho";
    private const string StatePath = "/_test/live/estado";
    private const string NameRequired = "Preencha o nome.";

    [Fact]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Pagina_vem_inteira_com_o_trecho_dentro_e_o_trecho_e_so_o_pedaco()
    {
        await using var host = HostIn(E2EEnvironment);
        using var client = ClientOf(host);
        await SetStateAsync(client, "Evidências", 200);

        // Quando a página e o trecho são pedidos
        var page = await ReadAsync(client, PagePath, HttpStatusCode.OK);
        var fragment = await ReadAsync(client, FragmentPath, HttpStatusCode.OK);

        // Então a página vem inteira, sem erro no formulário
        page.Should().StartWithEquivalentOf("<!DOCTYPE html>").And.Contain("</html>").And.Contain("<title>Exemplo · Juker</title>");
        PageContent.HeadingsOf(page).Should().Equal("Exemplo");
        page.Should().NotContain(NameRequired);

        // E o trecho é só o pedaço, desenhado igual ao que está dentro da página
        fragment.Should().Contain("Evidências").And.Contain("Tirar “Evidências” da lista?");
        fragment.Should().NotMatchRegex("(?i)<!doctype|<html|<head|<body|<title|<script|<h1");
        WithoutAction(page).Should().Contain(WithoutAction(fragment).Trim());

        // E o formulário dele diz para onde vai: sem isso, o Razor mandaria o envio para o endereço do trecho
        PostForm().Matches(fragment).Should().ContainSingle().Which.Value.Should().Contain($"action=\"{PagePath}\"");

        // E os dois acompanham o texto
        await SetStateAsync(client, "Boate Azul", 200);
        (await ReadAsync(client, PagePath, HttpStatusCode.OK)).Should().Contain("Boate Azul").And.NotContain("Evidências");
        (await ReadAsync(client, FragmentPath, HttpStatusCode.OK)).Should().Contain("Boate Azul").And.NotContain("Evidências");
    }

    [Theory]
    [InlineData("js/live.js")]
    [InlineData("js/page.js")]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Pagina_carrega_o_script_e_ele_vem_com_o_conteudo_do_repositorio(string script)
    {
        await using var host = HostIn(E2EEnvironment);
        using var client = ClientOf(host);
        var page = await ReadAsync(client, PagePath, HttpStatusCode.OK);

        // Dado o endereço do script na página, com a impressão digital
        var address = PageScripts.In(page).Should().ContainSingle(source => PageScripts.IsFor(source, script)).Subject;

        // Quando ele é baixado, então é o arquivo do repositório
        using var response = await client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var expected = await File.ReadAllTextAsync(
            RepositoryPaths.Combine("src", "Web", "Juker.Web", "wwwroot", script), TestContext.Current.CancellationToken);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().NotBeEmpty().And.Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Envio_sem_nome_volta_422_com_a_pagina_e_o_erro(string name)
    {
        await using var host = HostIn(E2EEnvironment);
        using var client = ClientOf(host);

        using var response = await SendNameAsync(client, name);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var page = await response.ReadPageAsync();
        PageContent.HeadingsOf(page).Should().Equal("Exemplo");
        page.Should().Contain(NameRequired);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Envio_com_nome_volta_303_para_a_pagina()
    {
        await using var host = HostIn(E2EEnvironment);
        using var client = ClientOf(host);

        using var response = await SendNameAsync(client, "Ana");

        response.StatusCode.Should().Be(HttpStatusCode.SeeOther);
        (response.Headers.Location?.OriginalString).Should().Be(PagePath);
    }

    [Theory]
    [InlineData(303)]
    [InlineData(401)]
    [InlineData(500)]
    [InlineData(502)]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Estado_escolhe_o_que_o_trecho_responde_e_a_pagina_continua_abrindo(int status)
    {
        await using var host = HostIn(E2EEnvironment);
        using var client = ClientOf(host);
        await SetStateAsync(client, "Evidências", 200);
        await ReadAsync(client, FragmentPath, HttpStatusCode.OK);

        // Quando o estado muda
        await SetStateAsync(client, "Evidências", status);

        // Então o trecho responde com ele, dali em diante
        for (var i = 0; i < 2; i++)
        {
            using var response = await client.GetAsync(new Uri(FragmentPath, UriKind.Relative), TestContext.Current.CancellationToken);
            ((int)response.StatusCode).Should().Be(status);
            if (status == 303)
            {
                (response.Headers.Location?.OriginalString).Should().Be("/");
            }

            if (status >= 500)
            {
                response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
                (await response.ReadPageAsync()).Should().ContainEquivalentOf("<html").And.ContainEquivalentOf("</html>");
            }
        }

        // E a página abre, e o trecho volta quando o estado volta
        await ReadAsync(client, PagePath, HttpStatusCode.OK);
        await SetStateAsync(client, "Boate Azul", 200);
        (await ReadAsync(client, FragmentPath, HttpStatusCode.OK)).Should().Contain("Boate Azul");
    }

    [Theory]
    [InlineData("""{ "text": "Boate Azul", "status": 404 }""")]
    [InlineData("""{ "text": "Boate Azul", "status": 0 }""")]
    [InlineData("""{ "text": "Boate Azul" }""")]
    [InlineData("""{ "text": null, "status": 401 }""")]
    [InlineData("""{ "status": 401 }""")]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Estado_invalido_responde_400_e_o_de_antes_continua(string body)
    {
        await using var host = HostIn(E2EEnvironment);
        using var client = ClientOf(host);
        await SetStateAsync(client, "Evidências", 200);

        // Quando chega um estado que o trecho não sabe responder
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(new Uri(StatePath, UriKind.Relative), content, TestContext.Current.CancellationToken);

        // Então ele é recusado, e nem o texto nem o status mudam
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadAsync(client, FragmentPath, HttpStatusCode.OK)).Should().Contain("Evidências").And.NotContain("Boate Azul");
        (await ReadAsync(client, PagePath, HttpStatusCode.OK)).Should().Contain("Evidências").And.NotContain("Boate Azul");
    }

    [Theory]
    [InlineData("Testing")]
    [InlineData("Staging")]
    [InlineData("Production")]
    [Trait("Spec", "SPEC-0048:IT-01")]
    public async Task Fora_do_ambiente_E2E_a_pagina_o_trecho_o_envio_e_o_estado_dao_404(string environment)
    {
        // Dado que em E2E as três rotas existem: o 404 não é porque elas faltam
        await using (var e2e = HostIn(E2EEnvironment))
        {
            using var own = ClientOf(e2e);
            await SetStateAsync(own, "Evidências", 200);
            await ReadAsync(own, PagePath, HttpStatusCode.OK);
            await ReadAsync(own, FragmentPath, HttpStatusCode.OK);
        }

        // Quando o host sobe em outro ambiente
        await using var host = HostIn(environment);
        using var client = ClientOf(host);

        await ReadAsync(client, PagePath, HttpStatusCode.NotFound);
        await ReadAsync(client, FragmentPath, HttpStatusCode.NotFound);
        using var sent = await SendNameAsync(client, "Ana");
        sent.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var state = await PostStateAsync(client, "Evidências", 200);
        state.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // O Razor completa o formulário sem action, como o do Dialog, com o endereço de quem o desenhou.
    private static string WithoutAction(string html) => Action().Replace(html, string.Empty);

    private static HostEnvironmentFactory HostIn(string environment) =>
        new(HostSettings.UnusedConnectionString, environment, services => services.AddJukerFakes());

    // Sem seguir o redirecionamento: o 303 é parte da resposta.
    private static HttpClient ClientOf(HostEnvironmentFactory host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> ReadAsync(HttpClient client, string path, HttpStatusCode status)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(status, "GET {0}", path);
        return await response.ReadPageAsync();
    }

    private static async Task<HttpResponseMessage> SendNameAsync(HttpClient client, string name)
    {
        using var content = new FormUrlEncodedContent([KeyValuePair.Create("nome", name)]);
        return await client.PostAsync(new Uri(PagePath, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static async Task SetStateAsync(HttpClient client, string text, int status)
    {
        using var response = await PostStateAsync(client, text, status);
        response.IsSuccessStatusCode.Should().BeTrue("POST {0} grava o estado, e respondeu {1}", StatePath, response.StatusCode);
    }

    private static Task<HttpResponseMessage> PostStateAsync(HttpClient client, string text, int status) =>
        client.PostAsJsonAsync(new Uri(StatePath, UriKind.Relative), new { text, status }, TestContext.Current.CancellationToken);

    [GeneratedRegex(" action=\"[^\"]*\"", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Action();

    [GeneratedRegex("<form\\b[^>]*\\bmethod=\"post\"[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PostForm();
}
