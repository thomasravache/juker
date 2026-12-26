using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Pular, pausar e continuar.</summary>
[Trait("Category", "Integration")]
public sealed class PlayerControlTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0023:IT-04")]
    public async Task Pular_com_a_tela_atrasada_nao_atinge_a_musica_nova_e_pular_tira_da_pausa()
    {
        // Dado três músicas da casa e a primeira tocando com a TV ligada
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync([], house: ["Primeira", "Segunda", "Terceira"]);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        await site.ShouldPlayAsync("Primeira");
        using var ana = await site.EnterAsync();
        var first = (await site.QueueAsync()).Now!.RequestId;

        // Quando ela pula, então a página já mostra a segunda
        (await ana.SendAsync("/admin/pular", ("requestId", first))).ShouldGoTo("/admin");
        (await ana.OpenAsync()).Section("Tocando agora").Should().Contain("Segunda");
        var second = (await site.QueueAsync()).Now!.RequestId;

        // E o mesmo pedido de novo, um malformado, um vazio e a falta dele deixam a segunda tocar
        foreach (var late in new object[] { first, "abc", "" })
        {
            (await ana.SendAsync("/admin/pular", ("requestId", late))).ShouldGoTo("/admin");
            (await site.QueueAsync()).Now!.RequestId.Should().Be(second);
        }

        (await ana.SendAsync("/admin/pular")).ShouldGoTo("/admin");
        (await site.QueueAsync()).Now!.RequestId.Should().Be(second);

        // Quando ela pausa, então a faixa aparece, e Pular vira a música e tira da pausa
        (await ana.SendAsync("/admin/pausar")).ShouldGoTo("/admin");
        var paused = await ana.OpenAsync();
        paused.Text.Should().Contain("Música pausada há 1 min.");
        paused.Section("Tocando agora").Should().Contain("Continuar").And.NotContain("Pausar");
        (await ana.SendAsync("/admin/pular", ("requestId", second))).ShouldGoTo("/admin");
        var third = await ana.OpenAsync();
        third.Section("Tocando agora").Should().Contain("Terceira").And.Contain("Pausar");
        third.Text.Should().NotContain("Música pausada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-04")]
    public async Task Pausar_e_Continuar_valem_tambem_repetidos()
    {
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync([], house: ["Primeira", "Segunda"]);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        using var ana = await site.EnterAsync();

        foreach (var (action, isPaused) in new[] { ("pausar", true), ("pausar", true), ("continuar", false), ("continuar", false) })
        {
            (await ana.SendAsync($"/admin/{action}")).ShouldGoTo("/admin");
            var text = (await ana.OpenAsync()).Text;
            text.Contains("Música pausada há 1 min.", StringComparison.Ordinal).Should().Be(isPaused);
        }

        await site.ShouldPlayAsync("Primeira");
    }
}
