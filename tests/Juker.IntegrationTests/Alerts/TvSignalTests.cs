using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

[Trait("Category", "Integration")]
public sealed class TvSignalTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0008:IT-01")]
    public async Task TV_calada_por_5_min_gera_um_aviso_e_a_volta_outro_so_do_bar_dela()
    {
        // Dado o Rock e o Samba com a TV tocando às 09:00
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);
        var rock = await host.AddBarAsync("rock", "Bar do Rock");
        var samba = await host.AddBarAsync("samba", "Bar do Samba");
        using var rockTv = await host.ConnectTvAsync(rock);
        using var sambaTv = await host.ConnectTvAsync(samba);
        await rockTv.PlayAsync();
        await sambaTv.PlayAsync();

        // Quando a do Rock se cala e a do Samba continua, então às 09:04:59 ainda não há aviso
        await CheckAtAsync("09:04:59");
        inbox.Calls.Should().BeEmpty();

        // E às 09:05:00 sai um, que não se repete às 09:06:00
        await CheckAtAsync("09:05:00");
        inbox.Texts.Should().Equal("TV do Bar do Rock sem sinal há 5 min.");
        await CheckAtAsync("09:06:00");
        inbox.Calls.Should().ContainSingle();

        // Quando ela volta a tocar às 09:08:00, então sai o da volta, e mais nada
        host.MoveTo("09:08:00");
        await rockTv.PlayAsync();
        await CheckAtAsync("09:08:00");
        inbox.Texts.Should().Equal("TV do Bar do Rock sem sinal há 5 min.", "Voltou ao normal no Bar do Rock (8 min).");

        // E cada um é um POST de JSON no endereço configurado; o AlertInbox já confere que o corpo só tem o texto
        inbox.Calls.Should().AllSatisfy(call =>
        {
            call.Method.Should().Be("POST");
            call.Path.Should().Be(inbox.Address.AbsolutePath);
            call.ContentType.Should().StartWith("application/json");
        });

        async Task CheckAtAsync(string hour)
        {
            host.MoveTo(hour);
            await sambaTv.PlayAsync();
            await host.CheckAsync();
        }
    }
}
