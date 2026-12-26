using System.Buffers.Text;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Cli;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Playback.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>Uma TV por bar, e o código dela em lugar nenhum além do cookie.</summary>
[Trait("Category", "Integration")]
public sealed class TvConnectionTests(PostgresFixture db)
{
    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Trace, new EventId(1, nameof(LogLeak)), "vazou {Secret}");

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-04")]
    public async Task Conectar_outra_TV_derruba_a_antiga_e_a_nova_segue_na_mesma_musica()
    {
        // Dado uma TV tocando A no ponto 62,4, em pausa e com o som bloqueado, e outra TV no samba
        await using var host = new PlaybackHost(db);
        using var old = await host.OpenTvAsync(host.Rock);
        using var elsewhere = await host.OpenTvAsync(host.Samba);
        var a = (await host.RequestAsync(host.Rock, 12, "A"))[0].RequestId;
        await old.IdleAsync();
        host.Advance(60);
        await old.SyncAsync(new TvMessage(a, "playing", 62.4, 60, Problem: "soundBlocked"));
        await host.SetPausedAsync(host.Rock, paused: true);
        (await host.StatusAsync(host.Rock)).Problem.Should().Be(PlayerProblem.SoundBlocked);

        // Quando outra TV é conectada, então só a antiga do rock recebe 401
        var session = await host.CallAsync((playback, ct) => playback.ConnectTvAsync(host.Rock.Id, ct));
        session.Tv.Should().Be(new TvIdentity(host.Rock.Id));
        session.ExpiresAt.Should().Be(host.Now + TimeSpan.FromDays(365));
        session.Token.Should().MatchRegex("^[A-Za-z0-9_-]{43}$", "é um código de SessionToken.Create");
        await old.ShouldBeRefusedAsync();
        await elsewhere.IdleAsync();

        // E o problema da antiga é esquecido, mas a música, o ponto e a pausa continuam
        var status = await host.StatusAsync(host.Rock);
        (status.Connected, status.Problem, status.Position, status.Paused).Should().Be((true, null, TimeSpan.FromSeconds(62.4), true));
        using var current = host.Tv(session.Token);
        var reply = await current.IdleAsync();
        (reply.Now!.RequestId, reply.Now.StartAt, reply.Paused).Should().Be((a, 62.4, true));

        // Quando passam 365 dias, então a nova também deixa de valer
        host.Factory.Time.SetUtcNow(session.ExpiresAt.AddSeconds(-1));
        await current.IdleAsync();
        (await host.StatusAsync(host.Rock)).Connected.Should().BeTrue();
        host.Factory.Time.SetUtcNow(session.ExpiresAt);
        await current.ShouldBeRefusedAsync();
        (await host.StatusAsync(host.Rock)).Connected.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-04")]
    public async Task TV_nova_nao_herda_o_problema_nem_a_conta_da_posicao_parada()
    {
        // Dado A parada no mesmo ponto há 40 s, com a TV avisando que o som está bloqueado
        await using var host = new PlaybackHost(db);
        using var old = await host.OpenTvAsync(host.Rock);
        var a = (await host.RequestAsync(host.Rock, 12, "A"))[0].RequestId;
        await old.IdleAsync();
        var blocked = new TvMessage(a, "playing", 62.4, 4, Problem: "soundBlocked");
        await old.SyncAsync(blocked);
        for (var elapsed = 0; elapsed < 40; elapsed += 10)
        {
            host.Advance(10);
            await old.SyncAsync(blocked);
        }

        // Quando outra TV é conectada, então não há problema, nem pela posição parada de antes
        using var current = await host.OpenTvAsync(host.Rock);
        await ShouldBeAsync(null);

        // E a conta recomeça na conexão: são mais 30 s até a posição parada ser problema
        foreach (var seconds in new[] { 10, 10, 9 })
        {
            host.Advance(seconds);
            await current.IdleAsync();
            await ShouldBeAsync(null);
        }

        host.Advance(1);
        await current.IdleAsync();
        await ShouldBeAsync(PlayerProblem.NotAdvancing);

        async Task ShouldBeAsync(PlayerProblem? expected)
        {
            var status = await host.StatusAsync(host.Rock);
            (status.Online, status.Problem).Should().Be((true, expected));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-04")]
    public async Task O_freio_continua_quando_a_TV_e_trocada()
    {
        // Dado três falhas seguidas
        await using var host = new PlaybackHost(db);
        using var old = await host.OpenTvAsync(host.Rock);
        var requests = await host.RequestAsync(host.Rock, 12, "A", "B", "C", "D");
        await old.IdleAsync();
        foreach (var request in requests.Take(3))
        {
            await old.FailAsync(request.RequestId);
        }

        // Quando outra TV chega 10 s depois, então ela espera os 20 s que faltam
        host.Advance(10);
        using var current = await host.OpenTvAsync(host.Rock);
        var reply = await current.IdleAsync();
        (reply.Now, reply.RetryIn).Should().Be((null, 20));
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-04")]
    public async Task Duas_TVs_conectadas_ao_mesmo_tempo_num_bar_novo_deixam_uma_valendo()
    {
        await using var host = new PlaybackHost(db);
        for (var round = 1; round <= 5; round++)
        {
            // Quando as primeiras gravações do bar chegam juntas, então todas dão certo
            var venue = host.AddVenue();
            var tokens = new string[4];
            await PlaybackHost.TogetherAsync(
            [
                .. Enumerable.Range(0, tokens.Length).Select<int, Func<Task>>(index => async () => tokens[index] = await host.ConnectAsync(venue)),
                () => host.SetPausedAsync(venue, paused: true),
                () => host.StatusAsync(venue),
            ]);

            // E uma TV só vale, e a pausa também
            var valid = 0;
            foreach (var token in tokens)
            {
                valid += await host.CallAsync((playback, ct) => playback.FindTvAsync(token, ct)) is null ? 0 : 1;
            }

            valid.Should().Be(1, "rodada {0}", round);
            (await host.StatusAsync(venue)).Paused.Should().BeTrue();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-04")]
    public async Task Codigo_desconhecido_nao_e_de_bar_nenhum()
    {
        await using var host = new PlaybackHost(db);
        var token = await host.ConnectAsync(host.Rock);
        (await host.CallAsync((playback, ct) => playback.FindTvAsync(token, ct))).Should().Be(new TvIdentity(host.Rock.Id));
        foreach (var other in new[] { "", "x", token.ToUpperInvariant(), $"{token}=", DatabaseRows.HashText(token) })
        {
            (await host.CallAsync((playback, ct) => playback.FindTvAsync(other, ct))).Should().BeNull();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-04")]
    public async Task Nenhum_codigo_nem_o_passe_ficam_no_banco_ou_no_log()
    {
        // Dado um log que guarda tudo, em todos os níveis, e duas TVs conectadas, uma depois da outra
        using var logs = new RecordingLoggerProvider();
        await using var host = new PlaybackHost(db, configure: services => RecordEverything(services, logs));
        var old = await host.ConnectAsync(host.Rock);
        await host.RequestAsync(host.Rock, 12, "A");
        using (var tv = host.Tv(old))
        {
            await tv.IdleAsync();
        }

        var token = await host.ConnectAsync(host.Rock);
        using (var tv = host.Tv(old))
        {
            await tv.ShouldBeRefusedAsync();
        }

        using (var tv = host.Tv(token))
        {
            var reply = await tv.IdleAsync();
            using var qr = await tv.GetQrAsync(reply.QrUrl);
            qr.EnsureSuccessStatusCode();
        }

        var pass = (await host.Sessions.GetPinAsync(host.Rock.Id, TestContext.Current.CancellationToken)).Pass;
        string[] secrets = [old, token, pass];

        // Então no banco só há o hash do código que vale, na tabela players
        var rows = await DatabaseRows.ReadAsync(host.Factory);
        rows.Where(row => HasAny(row.Text, secrets)).Should().BeEmpty();
        rows.Should().ContainSingle(row => row.Mentions(DatabaseRows.HashText(token)))
            .Which.Table.Should().EndWith(".players");
        rows.Should().NotContain(row => row.Mentions(DatabaseRows.HashText(old)));

        // A mesma busca acha cada um quando ele está lá, como texto e como bytes
        var values = string.Join(", ", secrets.Select(secret => $"('{secret}')"));
        await ModuleTables.ExecuteAsync(
            host.ConnectionString,
            $"""
            CREATE TABLE public.vazamento_texto AS SELECT secret FROM (VALUES {values}) AS leak (secret);
            CREATE TABLE public.vazamento_bytes AS SELECT convert_to(secret, 'UTF8') AS secret FROM public.vazamento_texto;
            """,
            TestContext.Current.CancellationToken);
        var leaked = await DatabaseRows.ReadAsync(host.Factory);
        secrets.Should().AllSatisfy(secret => leaked.Count(row => HasAny(row.Text, secret)).Should().Be(2));

        // E no log não há nenhum, nem com o SQL dos comandos e o endereço das requisições
        logs.EntityFramework.Should().Contain(record => record.Message.Contains("players", StringComparison.Ordinal));
        logs.Records.Should().Contain(record => record.Message.Contains(TvClient.QrPath, StringComparison.Ordinal));
        logs.Records.Where(record => HasAny(record.FullText, secrets)).Should().BeEmpty();

        // A mesma busca acha cada um quando ele está lá
        var logger = host.Factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Juker.Teste");
        foreach (var secret in secrets)
        {
            LogLeak(logger, secret, null);
            logs.Records.Should().ContainSingle(record => HasAny(record.FullText, secret));
        }
    }

    private static void RecordEverything(IServiceCollection services, RecordingLoggerProvider logs)
    {
        services.RemoveAll<ILoggerProvider>();
        services.AddSingleton<ILoggerProvider>(logs);
        services.PostConfigure<LoggerFilterOptions>(options =>
        {
            options.Rules.Clear();
            options.MinLevel = LogLevel.Trace;
        });
    }

    // Como texto, em hexadecimal (que é como o Postgres mostra uma coluna de bytes), em base64 e nos bytes que o código representa.
    private static bool HasAny(string text, params string[] secrets) => secrets.Any(secret =>
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        return text.Contains(secret, StringComparison.OrdinalIgnoreCase)
            || text.Contains(Convert.ToHexString(bytes), StringComparison.OrdinalIgnoreCase)
            || text.Contains(Convert.ToBase64String(bytes), StringComparison.Ordinal)
            || text.Contains(Convert.ToHexString(Base64Url.DecodeFromChars(secret)), StringComparison.OrdinalIgnoreCase);
    });
}
