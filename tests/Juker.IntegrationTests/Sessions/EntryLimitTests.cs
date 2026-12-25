using AwesomeAssertions;
using Juker.Infrastructure.Security;
using Juker.IntegrationTests.Cli;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

[Trait("Category", "Integration")]
public sealed class EntryLimitTests(PostgresFixture db)
{
    // Os três limites da spec: por aparelho e por rede em 10 minutos, por bar em 12 horas.
    private const int DeviceLimit = 5;
    private const int NetworkLimit = 60;
    private const int VenueLimit = 300;

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-05")]
    public async Task Cinco_codigos_errados_bloqueiam_o_aparelho_por_dez_minutos_menos_com_o_passe()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var device = Guid.NewGuid();

        // Dado que entrar com o código certo não gasta tentativa
        for (var time = 1; time <= 10; time++)
        {
            await host.OpenAsync(device, 12, pin.Code);
        }

        // Quando ele erra o código cinco vezes às 12:00
        await FailAsync(host, device, DeviceLimit);

        // Então a sexta é recusada mesmo com o código certo, de qualquer rede, e com o passe ele entra
        (await host.EnterAsync(device, 12, pin.Code)).Error.Should().Be(EntryErrors.TooManyAttempts);
        (await host.EnterAsync(device, 12, pin.Code, "outra-rede")).Error.Should().Be(EntryErrors.TooManyAttempts);
        await host.OpenAsync(device, 12, pin.Pass);

        // E outro aparelho da mesma rede entra com o código
        await host.OpenAsync(Guid.NewGuid(), 12, pin.Code);

        // E o primeiro ainda é recusado às 12:09 e entra às 12:11
        host.Time.SetUtcNow(SessionsHost.Noon.AddMinutes(9));
        (await host.EnterAsync(device, 12, pin.Code)).Error.Should().Be(EntryErrors.TooManyAttempts);
        host.Time.SetUtcNow(SessionsHost.Noon.AddMinutes(11));
        await host.OpenAsync(device, 12, pin.Code);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-05")]
    public async Task O_passe_entra_sem_consultar_o_limite_e_o_codigo_reserva_nas_tres_regras()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var reserved = new List<AttemptRule>();
        host.Limiter.OnReserved = reserved.Add;
        var old = await host.PinAsync();
        host.Time.SetUtcNow(SessionsHost.Noon.AddMinutes(15));
        var pin = await host.PinAsync();

        // Quando o passe da hora e o anterior entram, então o limite não é consultado nem gasto
        await host.OpenAsync(Guid.NewGuid(), 12, pin.Pass);
        await host.OpenAsync(Guid.NewGuid(), 12, old.Pass);
        host.Limiter.LongestKey.Should().Be(0);
        reserved.Should().BeEmpty();

        // E quem entra com o código reserva uma tentativa em cada regra do contrato
        await host.OpenAsync(Guid.NewGuid(), 12, pin.Code);
        host.Limiter.LongestKey.Should().BePositive();
        reserved.Should().BeEquivalentTo(
        [
            new AttemptRule("guest-device", DeviceLimit, TimeSpan.FromMinutes(10)),
            new AttemptRule("guest-network", NetworkLimit, TimeSpan.FromMinutes(10)),
            new AttemptRule("guest-venue", VenueLimit, TimeSpan.FromHours(12)),
        ]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-05")]
    public async Task Qualquer_outro_texto_e_codigo_errado_e_gasta_tentativa()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var otherCase = string.Concat(pin.Pass.Select(symbol =>
            char.IsAsciiLetterLower(symbol) ? char.ToUpperInvariant(symbol) : char.ToLowerInvariant(symbol)));
        string[] texts =
        [
            string.Empty, "   ", "abcd", "\0", "''; --", "٣٠٢٧", $"0{pin.Code}", pin.Code[..3], $"{pin.Code[..2]} {pin.Code[2..]}",
            otherCase, pin.Pass[..^1], $"{pin.Pass}A", $"{pin.Pass}=", new string('9', 60_000), new string('Z', 60_000),
        ];

        // Quando cada aparelho manda cinco desses textos, então todos são recusados como código errado
        foreach (var five in texts.Chunk(DeviceLimit))
        {
            var device = Guid.NewGuid();
            foreach (var text in five)
            {
                (await host.EnterAsync(device, 12, text)).Error.Should().Be(EntryErrors.PinInvalid);
            }

            // E contam no limite do aparelho
            (await host.EnterAsync(device, 12, pin.Code)).Error.Should().Be(EntryErrors.TooManyAttempts);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-05")]
    public async Task Aparelho_bloqueado_que_insiste_nao_gasta_o_limite_da_rede_nem_o_do_bar()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Dado um aparelho bloqueado
        var blocked = Guid.NewGuid();
        await FailAsync(host, blocked, DeviceLimit);

        // Quando ele insiste mais vezes do que a rede e o bar aguentam, então outro aparelho da mesma rede entra
        for (var time = 1; time <= VenueLimit; time++)
        {
            (await host.EnterAsync(blocked, 12, pin.Code)).Error.Should().Be(EntryErrors.TooManyAttempts);
        }

        await host.OpenAsync(Guid.NewGuid(), 12, pin.Code);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-06")]
    public async Task Cem_codigos_de_uma_vez_e_a_troca_de_rede_param_nos_limites_da_rede_e_do_bar()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Quando 100 aparelhos da mesma rede mandam o código errado ao mesmo tempo, então só 60 são conferidos
        var results = await FailTogetherAsync(host, 100, SessionsHost.BarNetwork);
        results.Count(result => result.Error == EntryErrors.PinInvalid).Should().Be(NetworkLimit);
        results.Count(result => result.Error == EntryErrors.TooManyAttempts).Should().Be(40);

        // E um aparelho novo dessa rede é recusado com o código certo e entra com o passe; de outra rede, entra com o código
        var sameNetwork = Guid.NewGuid();
        (await host.EnterAsync(sameNetwork, 12, pin.Code)).Error.Should().Be(EntryErrors.TooManyAttempts);
        await host.OpenAsync(sameNetwork, 12, pin.Pass);
        await host.OpenAsync(Guid.NewGuid(), 12, pin.Code, "rede-nova");

        // Quando mais 240 aparelhos, 60 em cada uma de outras quatro redes, mandam o código errado, então o bar chega a 300
        for (var network = 1; network <= 4; network++)
        {
            (await FailTogetherAsync(host, NetworkLimit, $"rede-{network}"))
                .Should().AllSatisfy(result => result.Error.Should().Be(EntryErrors.PinInvalid));
        }

        // E de uma rede nova o código certo é recusado, o passe entra e o Bar do Samba não mudou
        var device = Guid.NewGuid();
        (await host.EnterAsync(device, 12, pin.Code, "rede-5")).Error.Should().Be(EntryErrors.TooManyAttempts);
        await host.OpenAsync(device, 12, pin.Pass, "rede-5");
        var sambaPin = await host.PinAsync(SessionsHost.Samba);
        await host.OpenAsync(device, 12, sambaPin.Code, "rede-5", SessionsHost.Samba);

        // E às 23:59 ainda é recusado, sem que as recusas contem; às 00:01 as 12 horas passaram e ele entra
        host.Time.SetUtcNow(new DateTimeOffset(2030, 1, 1, 23, 59, 0, TimeSpan.Zero));
        var latePin = await host.PinAsync();
        for (var time = 1; time <= DeviceLimit; time++)
        {
            (await host.EnterAsync(device, 12, latePin.Code, "rede-5")).Error.Should().Be(EntryErrors.TooManyAttempts);
        }

        host.Time.SetUtcNow(new DateTimeOffset(2030, 1, 2, 0, 1, 0, TimeSpan.Zero));
        await host.OpenAsync(device, 12, (await host.PinAsync()).Code, "rede-5");
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-06")]
    public async Task Entrada_com_o_codigo_certo_devolve_as_reservas_da_rede_e_do_bar()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Quando entram mais aparelhos de uma rede do que os erros que ela aguenta, então todos entram
        for (var number = 1; number <= NetworkLimit + 1; number++)
        {
            await host.OpenAsync(Guid.NewGuid(), 12, pin.Code);
        }

        // E também quando, com os de outras redes, passam dos erros que o bar aguenta
        for (var number = NetworkLimit + 2; number <= VenueLimit + 1; number++)
        {
            await host.OpenAsync(Guid.NewGuid(), 12, pin.Code, $"rede-{number}");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-06")]
    public async Task Recusa_pelo_limite_da_rede_devolve_as_reservas_do_aparelho_e_do_bar()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Dado a rede do bar bloqueada
        await FailTogetherAsync(host, NetworkLimit, SessionsHost.BarNetwork);

        // Quando um aparelho insiste nela mais vezes do que ele e o bar aguentam, então por outra rede ele entra
        var device = Guid.NewGuid();
        for (var time = 1; time <= VenueLimit; time++)
        {
            (await host.EnterAsync(device, 12, pin.Code)).Error.Should().Be(EntryErrors.TooManyAttempts);
        }

        await host.OpenAsync(device, 12, pin.Code, "outra-rede");
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-06")]
    public async Task Recusa_pelo_limite_do_bar_devolve_as_reservas_do_aparelho_e_da_rede()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Dado o Bar do Rock bloqueado por erros de cinco redes
        for (var network = 1; network <= VenueLimit / NetworkLimit; network++)
        {
            await FailTogetherAsync(host, NetworkLimit, $"rede-{network}");
        }

        // Quando um aparelho de outra rede insiste mais vezes do que ele e a rede aguentam
        var device = Guid.NewGuid();
        for (var time = 1; time <= NetworkLimit; time++)
        {
            (await host.EnterAsync(device, 12, pin.Code)).Error.Should().Be(EntryErrors.TooManyAttempts);
        }

        // Então no Bar do Samba ele entra, pela mesma rede e com o código de lá
        var sambaPin = await host.PinAsync(SessionsHost.Samba);
        await host.OpenAsync(device, 12, sambaPin.Code, venue: SessionsHost.Samba);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-06")]
    public async Task Entrada_cancelada_antes_da_conferencia_nao_gasta_o_limite()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Quando as entradas com o código certo são canceladas logo que começam a reservar
        var device = await FailUpToEveryLimitAsync(async phone =>
        {
            using var canceled = new CancellationTokenSource();
            host.Limiter.OnReserved = _ => canceled.Cancel();
            var enter = () => host.CallAsync((sessions, _) => sessions.EnterAsync(
                new EntryAttempt(SessionsHost.Rock.Id, 12, pin.Code, phone, SessionsHost.BarNetwork), canceled.Token));
            await enter.Should().ThrowAsync<OperationCanceledException>();
        });

        // Então o aparelho ainda entra
        host.Limiter.OnReserved = _ => { };
        (await host.EnterAsync(device, 12, pin.Code)).Error.Should().BeNull("entrada cancelada não é código errado");
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-06")]
    public async Task Falha_do_banco_antes_da_conferencia_nao_gasta_o_limite()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Dado o schema do módulo, achado pela linha de quem já entrou
        var session = await host.OpenAsync(Guid.NewGuid(), 12, pin.Pass);
        var schema = (await DatabaseRows.ReadAsync(host.Factory))
            .Should().ContainSingle(row => row.Mentions(DatabaseRows.HashText(session.Token))).Subject.Table.Split('.')[0];

        // Quando o banco recusa as entradas, porque as tabelas do módulo sumiram por um instante
        await ModuleTables.ExecuteAsync(host.ConnectionString, $"ALTER SCHEMA {schema} RENAME TO sessoes_fora", ct);
        var device = await FailUpToEveryLimitAsync(async phone =>
        {
            var enter = () => host.EnterAsync(phone, 12, pin.Code);
            (await enter.Should().ThrowAsync<Exception>()).Which.GetBaseException()
                .Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.UndefinedTable);
        });
        await ModuleTables.ExecuteAsync(host.ConnectionString, $"ALTER SCHEMA sessoes_fora RENAME TO {schema}", ct);

        // Então, com o banco de volta, o aparelho ainda entra
        (await host.EnterAsync(device, 12, pin.Code)).Error.Should().BeNull("falha do banco não é código errado");
    }

    // Um aparelho erra o código, uma vez depois da outra.
    private static async Task FailAsync(SessionsHost host, Guid device, int times)
    {
        for (var time = 1; time <= times; time++)
        {
            (await host.EnterAsync(device, 12, host.WrongCode)).Error.Should().Be(EntryErrors.PinInvalid);
        }
    }

    // Aparelhos novos, todos da mesma rede, mandam o código errado ao mesmo tempo.
    private static Task<Result<GuestSession>[]> FailTogetherAsync(SessionsHost host, int devices, string network)
    {
        Func<ISessionsModule, CancellationToken, Task<Result<GuestSession>>> fail = (sessions, ct) =>
            sessions.EnterAsync(new EntryAttempt(SessionsHost.Rock.Id, 12, host.WrongCode, Guid.NewGuid(), network), ct);
        return host.TogetherAsync([.. Enumerable.Repeat(fail, devices)]);
    }

    // 5 vezes cada aparelho, que é o limite dele, e 300 ao todo, que passa do da rede e chega ao do bar: se a falha gastar um
    // dos três, a próxima entrada é recusada. Devolve um dos aparelhos.
    private static async Task<Guid> FailUpToEveryLimitAsync(Func<Guid, Task> enterAndFail)
    {
        var devices = Enumerable.Range(0, VenueLimit / DeviceLimit).Select(_ => Guid.NewGuid()).ToList();
        foreach (var device in devices)
        {
            for (var time = 1; time <= DeviceLimit; time++)
            {
                await enterAndFail(device);
            }
        }

        return devices[0];
    }
}
