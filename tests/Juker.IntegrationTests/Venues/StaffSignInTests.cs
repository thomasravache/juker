using AwesomeAssertions;
using Juker.Infrastructure.Security;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Cli;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Venues;

[Trait("Category", "Integration")]
public sealed class StaffSignInTests(PostgresFixture db)
{
    // Tem um símbolo que o Juker nunca sorteia: não é a senha de ninguém.
    private const string WrongPassword = "0000-0000-0000-0000";

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-07")]
    public async Task Senha_errada_e_usuario_que_nao_existe_recebem_a_mesma_resposta_com_o_mesmo_trabalho()
    {
        // Dado Ana e um conferidor de senha que conta
        var checks = new PasswordChecks();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(checks.Register);
        var password = await CreateAnaAsync(factory);
        checks.Hashes.Should().BeEmpty();

        // Quando entram a senha errada, um usuário que não existe e a senha certa, cada um numa rede
        var wrongPassword = await factory.SignInAsync("ana", WrongPassword, "rede-a");
        checks.Hashes.Should().HaveCount(1);
        var unknownUser = await factory.SignInAsync("ninguem", WrongPassword, "rede-b");
        checks.Hashes.Should().HaveCount(2);
        await factory.OpenSessionAsync("ana", password, "rede-c");
        checks.Hashes.Should().HaveCount(3);

        // Então a resposta dos dois primeiros é a mesma
        wrongPassword.Error.Should().Be(StaffErrors.InvalidCredentials);
        unknownUser.Error.Should().Be(StaffErrors.InvalidCredentials);

        // E o hash conferido para quem não existe custa o mesmo que o de verdade
        WorkOf(checks.Hashes[1]).Should().Be(WorkOf(checks.Hashes[0]));
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-08")]
    public async Task Cinco_erros_no_mesmo_usuario_e_rede_bloqueiam_ate_a_janela_passar()
    {
        await using var factory = new JukerApiFactory(db);
        var password = await CreateAnaAsync(factory);

        // Dado que entrar com a senha certa não gasta tentativa
        for (var time = 1; time <= 10; time++)
        {
            await factory.OpenSessionAsync("ana", password, "rede-a");
        }

        // Quando ela erra cinco vezes às 12:00, escrevendo o usuário de três jeitos
        foreach (var userName in new[] { "ana", "Ana", "ANA", "ana", "Ana" })
        {
            (await factory.SignInAsync(userName, WrongPassword, "rede-a")).Error.Should().Be(StaffErrors.InvalidCredentials);
        }

        // Então a sexta é recusada mesmo com a senha certa, e de outra rede ela entra
        (await factory.SignInAsync("ana", password, "rede-a")).Error.Should().Be(StaffErrors.TooManyAttempts);
        await factory.OpenSessionAsync("ana", password, "rede-b");

        // E, na primeira rede, ainda é recusada às 12:14 e entra às 12:16
        factory.Time.SetUtcNow(new DateTimeOffset(2030, 1, 1, 12, 14, 0, TimeSpan.Zero));
        (await factory.SignInAsync("ana", password, "rede-a")).Error.Should().Be(StaffErrors.TooManyAttempts);
        factory.Time.SetUtcNow(new DateTimeOffset(2030, 1, 1, 12, 16, 0, TimeSpan.Zero));
        await factory.OpenSessionAsync("ana", password, "rede-a");
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-08")]
    public async Task Usuario_bloqueado_nao_gasta_o_limite_da_rede_nem_volta_com_senha_nova()
    {
        await using var factory = new JukerApiFactory(db);
        var password = await CreateAnaAsync(factory);
        var betoPassword = await factory.CreateStaffAsync("rock", "beto", "Beto");

        // Dado Ana bloqueada na rede do bar
        for (var time = 1; time <= 5; time++)
        {
            (await factory.SignInAsync("ana", WrongPassword, "rede-a")).Error.Should().Be(StaffErrors.InvalidCredentials);
        }

        // Quando ela insiste mais vezes do que a rede aguenta, então as recusas não contam e o Beto entra pela mesma rede
        for (var time = 1; time <= 30; time++)
        {
            (await factory.SignInAsync("ana", password, "rede-a")).Error.Should().Be(StaffErrors.TooManyAttempts);
        }

        await factory.OpenSessionAsync("beto", betoPassword, "rede-a");

        // E senha nova não desfaz o bloqueio: ela só entra por outra rede
        var newPassword = VenuesShortcuts.ShownPassword(await factory.RunOkAsync("staff", "--venue", "rock", "--user", "ana"));
        (await factory.SignInAsync("ana", newPassword, "rede-a")).Error.Should().Be(StaffErrors.TooManyAttempts);
        await factory.OpenSessionAsync("ana", newPassword, "rede-b");
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-08")]
    public async Task Entrada_certa_devolve_tambem_a_reserva_da_rede()
    {
        await using var factory = new JukerApiFactory(db);
        var password = await CreateAnaAsync(factory);

        // Quando a senha certa entra mais vezes do que os 30 erros que a rede aguenta, então todas entram
        for (var time = 1; time <= 31; time++)
        {
            (await factory.SignInAsync("ana", password, "rede-a")).Error.Should().BeNull("a entrada {0} tem a senha certa", time);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-08")]
    public async Task Usuario_enorme_conta_como_os_outros_sem_ir_inteiro_para_a_chave_do_limite()
    {
        // Dado dois usuários de 60 mil letras que só diferem na última
        var one = new string('a', 59_999) + "b";
        var other = new string('a', 59_999) + "c";
        await using var factory = new JukerApiFactory(db);
        var limiter = new ObservedAttemptLimiter(factory.Time);
        factory.ConfigureServices(services => services.AddSingleton<IAttemptLimiter>(limiter));

        // Quando um deles erra cinco vezes, então a sexta é recusada, escrito como for
        for (var time = 1; time <= 5; time++)
        {
            (await factory.SignInAsync(one, WrongPassword, "rede-a")).Error.Should().Be(StaffErrors.InvalidCredentials);
        }

        (await factory.SignInAsync($" {one.ToUpperInvariant()} ", WrongPassword, "rede-a")).Error.Should().Be(StaffErrors.TooManyAttempts);

        // E o outro usuário e a outra rede contam separado
        (await factory.SignInAsync(other, WrongPassword, "rede-a")).Error.Should().Be(StaffErrors.InvalidCredentials);
        (await factory.SignInAsync(one, WrongPassword, "rede-b")).Error.Should().Be(StaffErrors.InvalidCredentials);

        // E nenhuma chave guardou o texto inteiro: 256 sobra para a rede, um usuário de 40 letras ou um hash
        limiter.LongestKey.Should().BeInRange(1, 256);
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-08")]
    public async Task Entrada_cancelada_antes_da_conferencia_nao_gasta_o_limite()
    {
        await using var factory = new JukerApiFactory(db);
        var limiter = new ObservedAttemptLimiter(factory.Time);
        factory.ConfigureServices(services => services.AddSingleton<IAttemptLimiter>(limiter));
        var password = await CreateAnaAsync(factory);

        // Quando as entradas são canceladas com as duas reservas já feitas, antes da consulta ao banco
        await FailUpToBothLimitsAsync(async userName =>
        {
            using var canceled = new CancellationTokenSource();
            limiter.OnReserved = rule =>
            {
                if (string.Equals(rule.Name, "staff-user", StringComparison.Ordinal))
                {
                    canceled.Cancel();
                }
            };
            await using var scope = factory.Services.CreateAsyncScope();
            var accounts = scope.ServiceProvider.GetRequiredService<IStaffAccounts>();
            var signIn = () => accounts.SignInAsync(userName, password, "rede-a", canceled.Token);
            await signIn.Should().ThrowAsync<OperationCanceledException>();
        });

        // Então a Ana ainda entra
        limiter.OnReserved = _ => { };
        (await factory.SignInAsync("ana", password, "rede-a")).Error.Should().BeNull("entrada cancelada não é senha errada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-08")]
    public async Task Falha_do_banco_antes_da_conferencia_nao_gasta_o_limite()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new JukerApiFactory(db);
        var password = await CreateAnaAsync(factory);
        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;

        // Quando o banco recusa a consulta da pessoa, porque as tabelas do módulo sumiram por um instante
        await ModuleTables.ExecuteAsync(connectionString, "ALTER SCHEMA venues RENAME TO venues_fora", ct);
        await FailUpToBothLimitsAsync(async userName =>
        {
            var signIn = () => factory.SignInAsync(userName, password, "rede-a");
            (await signIn.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.UndefinedTable);
        });
        await ModuleTables.ExecuteAsync(connectionString, "ALTER SCHEMA venues_fora RENAME TO venues", ct);

        // Então, com o banco de volta, a Ana ainda entra
        (await factory.SignInAsync("ana", password, "rede-a")).Error.Should().BeNull("falha do banco não é senha errada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-09")]
    public async Task Trinta_erros_com_usuarios_diferentes_bloqueiam_a_rede()
    {
        await using var factory = new JukerApiFactory(db);
        var password = await CreateAnaAsync(factory);

        // Dado 30 tentativas erradas na mesma rede, cada uma com um usuário
        for (var number = 1; number <= 30; number++)
        {
            (await factory.SignInAsync($"usuario-{number}", WrongPassword, "rede-a")).Error
                .Should().Be(StaffErrors.InvalidCredentials, "a tentativa {0} ainda cabe no limite da rede", number);
        }

        // Quando a Ana entra com a senha certa, então por essa rede é recusada e por outra entra
        (await factory.SignInAsync("ana", password, "rede-a")).Error.Should().Be(StaffErrors.TooManyAttempts);
        await factory.OpenSessionAsync("ana", password, "rede-b");
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-10")]
    public async Task Cinquenta_senhas_ao_mesmo_tempo_nao_furam_a_contagem()
    {
        const int Attempts = 50;
        var ct = TestContext.Current.CancellationToken;

        // Dado Ana e um conferidor de senha que conta
        var checks = new PasswordChecks();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(checks.Register);
        await CreateAnaAsync(factory);

        // Quando 50 senhas erradas saem juntas da mesma rede, cada uma na própria requisição
        var together = new Rendezvous(Attempts);
        var results = await Task.WhenAll(Enumerable.Range(0, Attempts).Select(_ => Task.Run(
            async () =>
            {
                await using var scope = factory.Services.CreateAsyncScope();
                var accounts = scope.ServiceProvider.GetRequiredService<IStaffAccounts>();
                await together.ArriveAsync(ct);
                return await accounts.SignInAsync("ana", WrongPassword, "rede-a", ct);
            },
            ct)));

        // Então só 5 são conferidas
        results.Count(result => result.Error == StaffErrors.InvalidCredentials).Should().Be(5);
        results.Count(result => result.Error == StaffErrors.TooManyAttempts).Should().Be(45);
        checks.Hashes.Should().HaveCount(5);
    }

    // 5 vezes a Ana, que é o limite dela, e 30 ao todo, que é o da rede: se a falha gastar um dos dois, a próxima é recusada.
    private static async Task FailUpToBothLimitsAsync(Func<string, Task> signInAndFail)
    {
        foreach (var userName in new[] { "ana", "bia", "caio", "duda", "enzo", "flora" })
        {
            for (var time = 1; time <= 5; time++)
            {
                await signInAndFail(userName);
            }
        }
    }

    private static async Task<string> CreateAnaAsync(JukerApiFactory factory)
    {
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        return await factory.CreateStaffAsync("rock", "ana", "Ana");
    }

    // Os 13 primeiros bytes do formato do PasswordHasher dizem o algoritmo, as repetições e o tamanho do sal; o resto, com o
    // sal e o resultado, conta só pelo tamanho.
    private static (string Header, int Length) WorkOf(string hash)
    {
        var bytes = Convert.FromBase64String(hash);
        bytes.Length.Should().BeGreaterThan(13);
        return (Convert.ToHexString(bytes[..13]), bytes.Length);
    }
}
