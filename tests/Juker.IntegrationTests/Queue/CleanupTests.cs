using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class CleanupTests(PostgresFixture db)
{
    // Números que não aparecem em mais nada: é por eles que se acha a linha do bloqueio.
    private const int OldBlocked = 287;
    private const int RecentBlocked = 288;

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-13")]
    public async Task Limpeza_diaria_apaga_pedidos_e_bloqueios_com_mais_de_trinta_dias_de_todos_os_bares()
    {
        using var logs = new RecordingLoggerProvider();
        await using var host = new QueueHost(db, configure: services => services.AddSingleton<ILoggerProvider>(logs));

        // Dado, em dois bares, um pedido de comanda, uma música da casa e um bloqueio no dia 1º, e outros no dia 3
        host.MoveTo("20:00");
        var old = await FillAsync(host, OldBlocked, "antiga");
        host.MoveTo("20:00", day: 3);
        var recent = await FillAsync(host, RecentBlocked, "recente");
        var before = await DatabaseRows.ReadAsync(host.Factory);
        foreach (var trace in old.Concat(recent))
        {
            before.Should().Contain(row => trace.IsMatch(row.Text), "{0} tem de estar no banco antes da limpeza", trace);
        }

        // Quando a limpeza roda duas vezes, 31 dias depois dos primeiros e 29 depois dos outros
        host.Factory.Time.Advance(TimeSpan.FromDays(29));
        await host.Factory.RunDailyJobsAsync();
        await host.Factory.RunDailyJobsAsync();

        // Então dos primeiros não sobra linha nenhuma, e as dos outros continuam iguais
        var after = await DatabaseRows.ReadAsync(host.Factory);
        after.Where(row => old.Exists(trace => trace.IsMatch(row.Text))).Should().BeEmpty();
        after.Should().Contain(before.Where(row => recent.Exists(trace => trace.IsMatch(row.Text))));

        // E o log diz quantos saíram: 4 pedidos e 2 bloqueios
        var messages = logs.Records.Where(record => record.Level == LogLevel.Information).Select(record => record.Message).ToList();
        messages.Should().Contain(message => Regex.IsMatch(message, @"\b4\b[^\d]*pedido|pedido[^\d]*\b4\b", RegexOptions.IgnoreCase, Regex.InfiniteMatchTimeout));
        messages.Should().Contain(message => Regex.IsMatch(message, @"\b2\b[^\d]*bloqueio|bloqueio[^\d]*\b2\b", RegexOptions.IgnoreCase, Regex.InfiniteMatchTimeout));
    }

    // Enche os dois bares e devolve o que identifica as linhas: os códigos dos pedidos, os aparelhos e a comanda bloqueada.
    private static async Task<List<Regex>> FillAsync(QueueHost host, int blocked, string suffix)
    {
        List<string> traces = [];
        foreach (var venue in new[] { host.Rock, host.Samba })
        {
            var house = host.AddSong($"Da casa {suffix} {venue.Value:N}");
            host.SetHousePlaylist(venue, house);
            var guest = host.Guest(12, venue);
            var request = await host.RequestAsync(guest, host.AddSong($"Pedida {suffix} {venue.Value:N}"));
            var played = await host.StartAsync(house, houseFirst: true, venue);
            (await host.FinishAsync(played.RequestId, FinishReason.Played, venue)).Should().BeTrue();
            (await host.BlockAsync(blocked, venue)).Error.Should().BeNull();
            traces.AddRange([$"{request.RequestId}", $"{guest.DeviceId}", $"{played.RequestId}", BlockOf(venue, blocked)]);
        }

        return [.. traces.Select(trace => new Regex(trace, RegexOptions.IgnoreCase, Regex.InfiniteMatchTimeout))];
    }

    // A linha tem o bar e, num campo só dela, o número da comanda.
    private static string BlockOf(VenueId venue, int comanda) => $@"^(?=.*{venue.Value}).*(?<![\w:.-]){comanda}(?![\w:.-])";
}
