using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Bloquear e desbloquear uma comanda.</summary>
[Trait("Category", "Integration")]
public sealed class BlockTests(PostgresFixture db)
{
    private const string Invalid = "Comanda inválida.";

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-07")]
    public async Task Bloquear_tira_as_tres_musicas_e_Desbloquear_devolve_o_direito_de_pedir()
    {
        // Dado a comanda 12 com uma música tocando e duas esperando, e a 7 com uma
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Fio de Cabelo", "Tempo Perdido", "Boate Azul", "Sinônimos"]);
        await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        await site.RequestAsync(12, "Fio de Cabelo");
        await site.RequestAsync(12, "Tempo Perdido");
        await site.RequestAsync(7, "Boate Azul");
        using var ana = await site.EnterAsync();
        (await ana.OpenAsync()).Section("Comandas bloqueadas").Should().BeNull();

        // Quando ela bloqueia a 12, e de novo, então só a da 7 fica
        for (var time = 0; time < 2; time++)
        {
            (await ana.SendAsync("/admin/bloquear", ("comanda", 12))).ShouldGoTo("/admin");
            var page = await ana.OpenAsync();
            page.Section("Comandas bloqueadas").Should().MatchRegex(@"\b12\b.*Desbloquear");
            page.Text.Should().NotContainAny("Evidências", "Fio de Cabelo", "Tempo Perdido").And.Contain("Boate Azul");
        }

        (await site.TryRequestAsync(12, "Sinônimos")).Error.Should().Be(QueueErrors.ComandaBlocked);
        await tv.IdleAsync();
        await site.ShouldPlayAsync("Boate Azul");

        // Quando ela desbloqueia, então a parte some e a 12 pede de novo
        (await ana.SendAsync("/admin/desbloquear", ("comanda", 12))).ShouldGoTo("/admin");
        (await ana.OpenAsync()).Section("Comandas bloqueadas").Should().BeNull();
        await site.RequestAsync(12, "Sinônimos");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-07")]
    public async Task Comanda_que_nao_e_do_bar_e_recusada_sem_mudar_nada()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        (await ana.SendAsync("/admin/bloquear", ("comanda", 9))).ShouldGoTo("/admin");
        var before = await site.ReadStateAsync(site.Rock);

        foreach (var strange in new[] { "301", "0", "-9", "12a", "", " ", "9,5", "99999999999" })
        {
            (await ana.SendAsync("/admin/bloquear", ("comanda", strange))).ShouldRefuse(Invalid)
                .Section("Comandas bloqueadas").Should().MatchRegex(@"\b9\b");
        }

        foreach (var malformed in new[] { "12a", "" })
        {
            (await ana.SendAsync("/admin/desbloquear", ("comanda", malformed))).ShouldRefuse(Invalid);
        }

        (await ana.SendAsync("/admin/bloquear")).ShouldRefuse(Invalid);
        (await ana.SendAsync("/admin/desbloquear")).ShouldRefuse(Invalid);
        (await site.ReadStateAsync(site.Rock)).Should().Equal(before);
    }
}
