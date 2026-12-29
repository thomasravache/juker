using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Duas pessoas salvando os Ajustes: a segunda não desfaz a primeira sem saber (SPEC-0050, seção 3).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0050:IT-01")]
public sealed class SettingsConflictTests(PostgresFixture db)
{
    private const string Changed =
        "Outra pessoa mudou os ajustes enquanto você editava. Os campos já mostram o que vale agora: refaça a sua mudança e salve.";

    [Fact]
    public async Task O_segundo_a_salvar_ve_o_que_vale_agora_e_salva_pela_pagina_que_recebeu()
    {
        // Dado Ana e Beto com a página aberta e o limite 3
        await using var site = await AdminSite.OpenAsync(db);
        var password = await site.Factory.CreateStaffAsync("rock", "beto", "Beto");
        using var ana = await site.EnterAsync();
        using var beto = await site.EnterAsync("beto", password);
        var before = await site.Factory.ReadSettingsAsync("rock");
        before.MaxPendingPerComanda.Should().Be(3);
        var (hers, his) = (await ana.OpenSettingsAsync(), await beto.OpenSettingsAsync());

        // Quando a Ana salva o limite 2 e, depois, o Beto salva um nome novo pela página de antes
        (await ana.SaveFromAsync(hers, ("porComanda", 2))).ShouldBeSaved();
        var refused = await beto.SaveFromAsync(his, ("nome", "Rock Novo"));

        // Então ele lê o aviso no alto e vê nos campos o que vale agora, e nada dele foi gravado
        ShouldWarn(refused);
        (refused.ValueOf("nome"), refused.ValueOf("porComanda")).Should().Be(("Bar do Rock", "2"));
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before with { MaxPendingPerComanda = 2 });

        // E, ao salvar pela página que recebeu, valem o nome dele e o limite dela
        (await beto.SaveFromAsync(refused, ("nome", "Rock Novo"))).ShouldBeSaved();
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before with { Name = "Rock Novo", MaxPendingPerComanda = 2 });
    }

    [Fact]
    public async Task Sem_o_visto_ou_com_um_malformado_nada_muda()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        var before = await site.Factory.ReadSettingsAsync("rock");
        var changed = SettingsSteps.FormOf(await ana.OpenSettingsAsync(), ("porComanda", 2));

        ShouldWarn(await ana.SendAsync(
            SettingsSteps.Address, [.. changed.Where(field => !string.Equals(field.Name, SettingsSteps.Seen, StringComparison.Ordinal))]));
        ShouldWarn(await ana.SaveFromAsync(await ana.OpenSettingsAsync(), ("porComanda", 2), (SettingsSteps.Seen, "abc")));

        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
    }

    [Fact]
    public async Task Repetir_o_envio_que_ja_valeu_da_certo_sem_aviso()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        var open = await ana.OpenSettingsAsync();

        // Dois toques em "Salvar", com o espaço que o teclado do celular deixa no fim do nome
        for (var tap = 0; tap < 2; tap++)
        {
            (await ana.SaveFromAsync(open, ("nome", "Rock Novo "), ("porComanda", 2))).ShouldBeSaved();
        }

        var after = await site.Factory.ReadSettingsAsync("rock");
        (after.Name, after.MaxPendingPerComanda).Should().Be(("Rock Novo", 2));
    }

    [Fact]
    public async Task Depois_de_um_erro_de_campo_o_visto_continua_o_da_pagina_aberta()
    {
        // Dado a página que a Ana abriu e um campo que ela errou
        await using var site = await AdminSite.OpenAsync(db);
        var password = await site.Factory.CreateStaffAsync("rock", "beto", "Beto");
        using var ana = await site.EnterAsync();
        using var beto = await site.EnterAsync("beto", password);
        var open = await ana.OpenSettingsAsync();
        var wrong = await ana.SaveFromAsync(open, ("porComanda", "abc"));
        wrong.ShouldMark(("porComanda", "Use um número de 1 a 10."));
        wrong.ValueOf(SettingsSteps.Seen).Should().NotBeNullOrEmpty().And.Be(open.ValueOf(SettingsSteps.Seen));

        // Quando o Beto salva antes de ela corrigir, então ela também é avisada
        (await beto.SaveAsync(("buscas", 9))).ShouldBeSaved();
        ShouldWarn(await ana.SaveFromAsync(wrong, ("porComanda", 2)));
        var now = await site.Factory.ReadSettingsAsync("rock");
        (now.ExternalSearchesPerComanda, now.MaxPendingPerComanda).Should().Be((9, 3));
    }

    [Fact]
    public async Task Pagina_velha_com_um_campo_errado_recebe_so_o_aviso_e_as_regras_em_vigor()
    {
        // Dado a página que a Ana abriu antes de o Beto salvar
        await using var site = await AdminSite.OpenAsync(db);
        var password = await site.Factory.CreateStaffAsync("rock", "beto", "Beto");
        using var ana = await site.EnterAsync();
        using var beto = await site.EnterAsync("beto", password);
        var open = await ana.OpenSettingsAsync();
        (await beto.SaveAsync(("nome", "Rock Novo"), ("porComanda", 2))).ShouldBeSaved();
        var before = await site.Factory.ReadSettingsAsync("rock");

        // Quando ela salva por ela um campo errado e um certo
        var refused = await ana.SaveFromAsync(open, ("porComanda", "abc"), ("minutosMusica", 15));

        // Então lê só o aviso, e a página é a de quem a abre agora
        ShouldWarn(refused);
        var now = await ana.OpenSettingsAsync();
        string[] fields =
            ["nome", "comandaDe", "comandaAte", "porComanda", "minutosMusica", "minutosRepetir", "votosTirar", "buscas", SettingsSteps.Seen];
        fields.Select(refused.ValueOf).Should().Equal(fields.Select(now.ValueOf));
        (refused.ValueOf("nome"), refused.ValueOf("porComanda"), refused.ValueOf("minutosMusica")).Should().Be(("Rock Novo", "2", "10"));

        // E nada do que ela mandou foi gravado
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
    }

    /// <summary>422 com a página inteira, só este aviso, no alto, e nenhum campo marcado.</summary>
    private static void ShouldWarn(PanelPage page)
    {
        page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        page.Alerts().Should().Equal(Changed);
        page.Text.IndexOf(Changed, StringComparison.Ordinal).Should().BeLessThan(page.Text.IndexOf("Nome do bar", StringComparison.Ordinal));
        page.InvalidFields().Should().BeEmpty();
        page.Html.Should().Contain("</html>");
    }
}
