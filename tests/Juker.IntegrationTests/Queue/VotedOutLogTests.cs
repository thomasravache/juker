using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>O log da saída pelos votos: uma linha por saída, sem dizer quem votou (SPEC-0019).</summary>
[Trait("Category", "Integration")]
public sealed class VotedOutLogTests(PostgresFixture db)
{
    // Uma corrida só poderia dar certo por sorte.
    private const int Rounds = 5;

    // Números que não aparecem em mais nada: 261 a 270.
    private const int FirstVoter = 261;

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task So_o_voto_que_tira_a_musica_deixa_uma_linha_no_log()
    {
        // Dado o limite 2 e dois pedidos
        using var logs = new RecordingLoggerProvider();
        await using var host = new QueueHost(db, configure: services => services.AddSingleton<ILoggerProvider>(logs));
        host.SetRules(host.Rock, QueueHost.Rules with { VotesToRemove = 2 });
        var first = await host.RequestAsync(host.Guest(7), host.AddSong("Primeira"));
        var second = await host.RequestAsync(host.Guest(8), host.AddSong("Segunda"));

        // Quando um voto não basta, então não há linha
        await host.VoteAsync(first, -1, 261);
        await host.VoteAsync(second, 1, 261);
        await host.VoteAsync(second, -1, 262, 263);
        Lines(logs).Should().BeEmpty();

        // Quando o segundo voto tira a primeira, então há uma linha, e o voto recusado depois não faz outra
        await host.VoteAsync(first, -1, 264);
        ShouldBeTheExitOf(Lines(logs).Should().ContainSingle().Subject, first, host.Rock);
        (await host.VoteAsync(host.Guest(265), first, -1)).Error.Should().Be(QueueErrors.NotWaiting);
        Lines(logs).Should().HaveCount(1);

        // E a segunda, que sai quando a 261 tira a curtida, tem a dela
        await host.VoteAsync(second, 0, 261);
        Lines(logs).Should().HaveCount(2);
        ShouldBeTheExitOf(Lines(logs)[1], second, host.Rock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-05")]
    public async Task Votos_que_chegam_juntos_deixam_uma_linha_so()
    {
        using var logs = new RecordingLoggerProvider();
        await using var host = new QueueHost(db, configure: services => services.AddSingleton<ILoggerProvider>(logs));
        var song = host.AddSong("Odiada");

        for (var round = 1; round <= Rounds; round++)
        {
            var venue = host.AddVenue();
            var request = await host.RequestAsync(host.Guest(7, venue), song);

            await host.TogetherAsync<Result>(
            [
                .. Enumerable.Range(FirstVoter, 10)
                    .Select(comanda => host.Guest(comanda, venue))
                    .Select(guest => (Func<IQueueModule, IComandaBlocks, CancellationToken, Task<Result>>)(
                        (queue, _, ct) => queue.VoteAsync(guest, request.RequestId, -1, ct))),
            ]);

            Lines(logs).Should().HaveCount(round, "é uma saída por rodada");
            ShouldBeTheExitOf(Lines(logs)[^1], request, venue);
        }
    }

    // O bar e o pedido, e nenhum número das comandas que votaram. Os códigos saem antes: neles, 261 pode aparecer por acaso.
    private static void ShouldBeTheExitOf(string line, QueueItem request, VenueId venue)
    {
        var (ofRequest, ofVenue) = ($"{request.RequestId}", $"{venue.Value}");
        line.Should().Contain(ofRequest).And.Contain(ofVenue);
        Regex.Matches(line.Replace(ofRequest, "", StringComparison.Ordinal).Replace(ofVenue, "", StringComparison.Ordinal), "[0-9]+", RegexOptions.None, TimeSpan.FromSeconds(1))
            .Select(number => int.Parse(number.Value, CultureInfo.InvariantCulture))
            .Should().NotContain(number => number >= FirstVoter && number < FirstVoter + 10, "a linha não diz quem votou: {0}", line);
    }

    // O que o módulo escreve, no nível que o bar usa.
    private static List<string> Lines(RecordingLoggerProvider logs) =>
    [
        .. logs.Records
            .Where(record => record.Level >= LogLevel.Information && record.Category.StartsWith("Juker.Modules.Queue", StringComparison.Ordinal))
            .Select(record => record.Message),
    ];
}
