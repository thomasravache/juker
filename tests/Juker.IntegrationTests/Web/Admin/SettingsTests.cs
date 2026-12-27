using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>As regras da noite na página Ajustes (SPEC-0040, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class SettingsTests(PostgresFixture db)
{
    private const string NameError = "Escreva o nome do bar, de 2 a 60 letras.";
    private const string ComandasError = "Use números de 1 a 99.999, o menor primeiro.";
    private const string MaxPendingError = "Use um número de 1 a 10.";
    private const string UpToFiftyError = "Use um número de 0 a 50.";

    private static readonly string[] AllFields =
        ["nome", "comandaDe", "comandaAte", "porComanda", "minutosMusica", "minutosRepetir", "votosTirar", "buscas"];

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-02")]
    public async Task Salvar_vale_no_pedido_seguinte_e_nao_desfaz_o_que_ja_foi_aceito()
    {
        // Dado a comanda 12 com dois pedidos esperando e a 250 dentro do bar, com limite 3 e faixa 1–300
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido"]);
        using var twelve = site.Phone();
        using var far = site.Phone();
        var code = (await site.PinAsync()).Code;
        (await twelve.SendAsync("/b/rock", ("comanda", 12), ("codigo", code))).ShouldGoTo("/b/rock/buscar");
        (await far.SendAsync("/b/rock", ("comanda", 250), ("codigo", code))).ShouldGoTo("/b/rock/buscar");
        await site.RequestAsync(12, "Evidências", device: twelve.Device);
        await site.RequestAsync(12, "Boate Azul");
        using var ana = await site.EnterAsync();

        // Quando a Ana abre os ajustes pelo painel, então vê os valores em vigor
        (await ana.OpenAsync()).ShouldBeOk().Html.Contains($"href=\"{SettingsSteps.Address}\"", StringComparison.Ordinal)
            .Should().BeTrue("o painel tem o link para os ajustes");
        var page = await ana.OpenSettingsAsync();
        AllFields.Select(page.ValueOf).Should().Equal("Bar do Rock", "1", "300", "3", "10", "60", "5", "5");
        page.Text.Should().ContainAll("Nenhuma música vetada.", "Nenhuma TV conectada.");

        // E, quando salva o limite 2 e a faixa até 200
        (await ana.SaveAsync(("porComanda", 2), ("comandaAte", 200))).ShouldBeSaved();

        // Então a página mostra o que ficou valendo
        var saved = await ana.GetAsync($"{SettingsSteps.Address}?feito=ajustes");
        saved.ShouldBeOk().Text.Should().Contain("Ajustes salvos. Já estão valendo.");
        (saved.ValueOf("porComanda"), saved.ValueOf("comandaAte")).Should().Be(("2", "200"));

        // O terceiro pedido da 12 é recusado, e os dois primeiros continuam na fila
        var refused = await twelve.SendAsync("/b/rock/pedidos", ("mediaId", (await site.SongAsync("Tempo Perdido")).MediaId));
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts.Should().ContainSingle().Which.Should().StartWith("Sua comanda já tem 2 músicas esperando.");
        await site.ShouldPlayAsync(null, "Evidências", "Boate Azul");

        // A 250 segue até o fim da noite, mas outro aparelho não entra com ela
        (await far.GetAsync("/b/rock/fila")).ShouldBeOk();
        using var late = site.Phone();
        (await late.SendAsync("/b/rock", ("comanda", 250), ("codigo", code)))
            .ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, "Comanda inválida. Confira o número na sua comanda.");
        (await late.SendAsync("/b/rock", ("comanda", 200), ("codigo", code))).ShouldGoTo("/b/rock/buscar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-03")]
    public async Task Campo_errado_volta_com_o_texto_dele_e_o_digitado_e_nada_muda()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        var before = await site.Factory.ReadSettingsAsync("rock");

        // Quando três campos estão errados e um certo muda junto
        var page = await ana.SaveAsync(("nome", ""), ("comandaDe", 300), ("comandaAte", 1), ("porComanda", "abc"), ("minutosMusica", 15));

        // Então cada um tem o texto dele, e o que foi digitado continua em todos
        page.ShouldMark(("nome", NameError), ("comandaDe", ComandasError), ("porComanda", MaxPendingError));
        AllFields.Select(page.ValueOf).Should().Equal("", "300", "1", "abc", "15", "60", "5", "5");
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);

        // E 999, mandado sem a tela, também é recusado (AB-03); com 10, grava
        (await ana.SaveAsync(("porComanda", 999))).ShouldMark(("porComanda", MaxPendingError)).ValueOf("porComanda").Should().Be("999");
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
        (await ana.SaveAsync(("porComanda", 10))).ShouldBeSaved();
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before with { MaxPendingPerComanda = 10 });
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-03")]
    public async Task O_que_nao_e_numero_inteiro_recebe_o_erro_do_proprio_campo()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        var before = await site.Factory.ReadSettingsAsync("rock");
        (string Field, string Message)[] numbers =
        [
            ("comandaDe", ComandasError), ("porComanda", MaxPendingError), ("minutosMusica", "Use um número de 3 a 20."),
            ("minutosRepetir", "Use um número de 0 a 240."), ("votosTirar", UpToFiftyError), ("buscas", UpToFiftyError),
        ];

        // Um campo por vez: vazio, com letras, quebrado, negativo e maior do que cabe num número
        foreach (var (field, message) in numbers)
        {
            foreach (var typed in new[] { "", "abc", "2,5", "2.5", "-1", "99999999999999999999" })
            {
                (await ana.SaveAsync((field, typed))).ShouldMark((field, message)).ValueOf(field).Should().Be(typed);
            }
        }

        // O segundo número da faixa também, com o erro dela
        foreach (var typed in new[] { "", "abc", "100000" })
        {
            (await ana.SaveAsync(("comandaAte", typed))).ShouldMark(("comandaDe", ComandasError)).ValueOf("comandaAte").Should().Be(typed);
        }

        // E o campo que não veio no formulário é um campo vazio
        (await ana.SaveWithoutAsync("nome", "comandaAte", "buscas"))
            .ShouldMark(("nome", NameError), ("comandaDe", ComandasError), ("buscas", UpToFiftyError));
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-03")]
    public async Task Nome_perde_os_espacos_das_pontas_e_nunca_derruba_a_pagina()
    {
        const string SixtyLetters = "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij";
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();

        (await ana.SaveAsync(("nome", $"  {SixtyLetters}  "))).ShouldBeSaved();
        (await site.Factory.FindVenueAsync("rock"))!.Name.Should().Be(SixtyLetters);

        // Só espaços, ou uma letra a mais, não serve
        foreach (var typed in new[] { "    ", $"{SixtyLetters}a" })
        {
            (await ana.SaveAsync(("nome", typed))).ShouldMark(("nome", NameError)).ValueOf("nome").Should().Be(typed);
        }

        (await site.Factory.FindVenueAsync("rock"))!.Name.Should().Be(SixtyLetters);

        // E o caractere que o Postgres não guarda não vira erro do servidor
        (await ana.SaveAsync(("nome", "Bar\u0000Novo"))).Status.Should().BeOneOf(HttpStatusCode.SeeOther, HttpStatusCode.UnprocessableEntity);
    }
}
