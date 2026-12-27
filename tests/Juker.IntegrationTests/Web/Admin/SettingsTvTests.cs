using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>"Desconectar a TV" na página Ajustes (SPEC-0040, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class SettingsTvTests(PostgresFixture db)
{
    private const string Done = $"{SettingsSteps.Address}?feito=tv";

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-06")]
    public async Task Desconectar_vale_na_batida_seguinte_e_guarda_a_musica_para_a_proxima_TV()
    {
        // Dado a TV do Rock tocando e a do Samba conectada
        await using var site = await AdminSite.OpenAsync(db);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        await tv.PlayAsync(playing.RequestId, 5);
        await site.RequestAsync(7, "Boate Azul");
        using var other = await site.ConnectTvAsync(samba);
        await other.IdleAsync();
        var now = (await site.QueueAsync()).Now;
        now!.RequestId.Should().Be(playing.RequestId);
        using var ana = await site.EnterAsync();
        (await ana.OpenSettingsAsync()).Html.Should().Contain($"action=\"{SettingsSteps.Disconnect}\"");

        // Quando a Ana desconecta duas vezes, então as duas dão certo
        for (var time = 0; time < 2; time++)
        {
            (await ana.SendAsync(SettingsSteps.Disconnect)).ShouldGoTo(Done);
        }

        // A TV do Rock não fala mais, e a música dela continua a mesma
        await tv.ShouldBeRefusedAsync();
        (await site.PlayerAsync()).Connected.Should().BeFalse();
        (await site.QueueAsync()).Now!.RequestId.Should().Be(playing.RequestId);
        await site.ShouldPlayAsync("Evidências", "Boate Azul");
        var page = (await ana.GetAsync(Done)).ShouldBeOk();
        page.Text.Should().ContainAll("TV desconectada.", "Nenhuma TV conectada.");
        page.Html.Should().NotContain(SettingsSteps.Disconnect);

        // A do Samba continua
        (await site.PlayerAsync(samba)).Connected.Should().BeTrue();
        await other.IdleAsync();

        // E a próxima TV do Rock recebe a mesma música
        using var next = await site.ConnectTvAsync();
        await next.IdleAsync();
        (await site.QueueAsync()).Now!.RequestId.Should().Be(playing.RequestId);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-06")]
    public async Task Bar_que_nunca_teve_TV_tambem_recebe_303()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();

        (await ana.SendAsync(SettingsSteps.Disconnect)).ShouldGoTo(Done);

        (await site.PlayerAsync()).Connected.Should().BeFalse();
    }
}
