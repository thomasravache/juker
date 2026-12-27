using AwesomeAssertions;
using Juker.Infrastructure.Security;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Cli;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>
/// A troca de senha pelo contrato (SPEC-0040, seção 6). Nenhuma mensagem de falha daqui mostra uma senha: as comparações
/// são por verdadeiro ou falso.
/// </summary>
[Trait("Category", "Integration")]
public sealed class PasswordChangeTests(PostgresFixture db)
{
    // Tem um símbolo que o Juker nunca sorteia: não é a senha de ninguém.
    private const string WrongPassword = "0000-0000-0000-0000";

    private static readonly Error Wrong = new("PASSWORD_WRONG", "A senha atual não confere.", ErrorType.Unauthorized);

    private static readonly Error TooMany =
        new("TOO_MANY_ATTEMPTS", "Muitas tentativas. Tente de novo em 15 minutos.", ErrorType.TooManyRequests);

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task So_a_sessao_de_keepToken_continua_e_ninguem_mais_e_atingido()
    {
        // Dado a Ana com três sessões, o Beto no mesmo bar e a Bia no outro
        await using var factory = new JukerApiFactory(db);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.CreateVenueAsync("samba", "Bar do Samba");
        var old = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var betoPassword = await factory.CreateStaffAsync("rock", "beto", "Beto");
        var biaPassword = await factory.CreateStaffAsync("samba", "bia", "Bia");
        var kept = await factory.OpenSessionAsync("ana", old);
        var others = new[] { await factory.OpenSessionAsync("ana", old, "rede-b"), await factory.OpenSessionAsync("ana", old, "rede-c") };
        var beto = await factory.OpenSessionAsync("beto", betoPassword);
        var bia = await factory.OpenSessionAsync("bia", biaPassword);

        // Quando a senha atual está errada, então nada acaba
        (await factory.ChangePasswordAsync(kept.Staff, WrongPassword, kept.Token)).Error.Should().Be(Wrong);
        (await factory.FindSessionAsync(others[0].Token)).Should().Be(kept.Staff);

        // Quando ela acerta, com maiúsculas e espaços no lugar dos hífens
        var changed = await factory.ChangePasswordAsync(kept.Staff, $" {old.ToUpperInvariant().Replace('-', ' ')} ", kept.Token);

        // Então só as outras sessões dela acabam
        changed.Error.Should().BeNull();
        (await factory.FindSessionAsync(kept.Token)).Should().Be(kept.Staff);
        foreach (var other in others)
        {
            (await factory.FindSessionAsync(other.Token)).Should().BeNull();
        }

        (await factory.FindSessionAsync(beto.Token)).Should().Be(beto.Staff);
        (await factory.FindSessionAsync(bia.Token)).Should().Be(bia.Staff);

        // E só a senha dela mudou
        (await factory.SignInAsync("ana", old, "rede-d")).Error.Should().Be(StaffErrors.InvalidCredentials);
        await factory.OpenSessionAsync("ana", changed.Value, "rede-d");
        await factory.OpenSessionAsync("beto", betoPassword, "rede-d");
        await factory.OpenSessionAsync("bia", biaPassword, "rede-d");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task KeepToken_que_nao_e_da_pessoa_nao_guarda_sessao_nenhuma_dela(bool isFromBeto)
    {
        await using var factory = new JukerApiFactory(db);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var ana = await factory.OpenSessionAsync("ana", password);
        var beto = await factory.OpenSessionAsync("beto", await factory.CreateStaffAsync("rock", "beto", "Beto"));

        (await factory.ChangePasswordAsync(ana.Staff, password, isFromBeto ? beto.Token : "código que não existe")).Error.Should().BeNull();

        (await factory.FindSessionAsync(ana.Token)).Should().BeNull();
        (await factory.FindSessionAsync(beto.Token)).Should().Be(beto.Staff);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task Limite_e_de_5_erradas_por_pessoa_em_15_minutos_e_a_certa_devolve_a_dela()
    {
        // Dado o limite de verdade, com as reservas anotadas
        var rules = new List<AttemptRule>();
        await using var factory = new JukerApiFactory(db);
        var limiter = new ObservedAttemptLimiter(factory.Time);
        factory.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IAttemptLimiter>(limiter)));
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var first = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var ana = await factory.OpenSessionAsync("ana", first);
        limiter.OnReserved = rules.Add;

        // Quando ela erra quatro vezes e acerta, então a certa não conta: cabe mais um erro, e só um
        for (var attempt = 0; attempt < 4; attempt++)
        {
            (await factory.ChangePasswordAsync(ana.Staff, WrongPassword, ana.Token)).Error.Should().Be(Wrong);
        }

        var second = await factory.ChangePasswordAsync(ana.Staff, first, ana.Token);
        second.Error.Should().BeNull();
        (await factory.ChangePasswordAsync(ana.Staff, WrongPassword, ana.Token)).Error.Should().Be(Wrong);
        (await factory.ChangePasswordAsync(ana.Staff, second.Value, ana.Token)).Error.Should().Be(TooMany, "a certa também espera");

        // E a regra é a do contrato
        rules.Distinct().Should().Equal(new AttemptRule("staff-password", 5, TimeSpan.FromMinutes(15)));

        // Quando os 15 minutos passam, então ela troca
        factory.Time.Advance(TimeSpan.FromMinutes(14));
        (await factory.ChangePasswordAsync(ana.Staff, second.Value, ana.Token)).Error.Should().Be(TooMany);
        factory.Time.Advance(TimeSpan.FromMinutes(1));
        (await factory.ChangePasswordAsync(ana.Staff, second.Value, ana.Token)).Error.Should().BeNull();
    }
    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task De_duas_trocas_juntas_com_a_mesma_senha_so_uma_vale()
    {
        // Dado a Ana, com a troca aberta em dois aparelhos
        await using var factory = new JukerApiFactory(db);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");

        // Repete porque a ordem das duas é sorte; quatro erros ainda cabem no limite dela
        for (var round = 1; round <= 4; round++)
        {
            var sessions = new[] { await factory.OpenSessionAsync("ana", password), await factory.OpenSessionAsync("ana", password) };
            var old = password;

            // Quando os dois mandam a mesma senha atual ao mesmo tempo
            var together = new Rendezvous(sessions.Length);
            var results = await Task.WhenAll(sessions.Select(session => Task.Run(
                async () =>
                {
                    await together.ArriveAsync(TestContext.Current.CancellationToken);
                    return await factory.ChangePasswordAsync(session.Staff, old, session.Token);
                },
                TestContext.Current.CancellationToken)));

            // Então um troca e o outro lê que a senha não confere
            results.Where(result => result.IsFailure).Select(result => result.Error)
                .Should().Equal([Wrong], "na rodada {0}, só uma troca vale", round);
            var winner = Array.FindIndex(results, result => result.IsSuccess);
            password = results[winner].Value;

            // E só a senha que apareceu entra, com só a sessão de quem trocou aberta
            (await factory.SignInAsync("ana", old, "rede-b")).Error.Should().Be(StaffErrors.InvalidCredentials);
            (await factory.FindSessionAsync(sessions[winner].Token)).Should().Be(sessions[winner].Staff);
            (await factory.FindSessionAsync(sessions[1 - winner].Token)).Should().BeNull();
            await factory.OpenSessionAsync("ana", password, "rede-b");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task Sessao_ja_encerrada_no_keepToken_nao_volta_a_valer()
    {
        // Dado a sessão do celular, encerrada pela troca que a Ana fez no tablet
        await using var factory = new JukerApiFactory(db);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var tablet = await factory.OpenSessionAsync("ana", password);
        var phone = await factory.OpenSessionAsync("ana", password);
        var first = await factory.ChangePasswordAsync(tablet.Staff, password, tablet.Token);
        first.Error.Should().BeNull();
        (await factory.FindSessionAsync(phone.Token)).Should().BeNull();

        // Quando um pedido do celular, que já tinha passado da porta, troca a senha de novo
        var second = await factory.ChangePasswordAsync(phone.Staff, first.Value, phone.Token);

        // Então a senha muda, e a sessão dele continua encerrada, como a do tablet agora
        second.Error.Should().BeNull();
        (await factory.FindSessionAsync(phone.Token)).Should().BeNull("sessão encerrada não volta");
        (await factory.FindSessionAsync(tablet.Token)).Should().BeNull();
        await factory.OpenSessionAsync("ana", second.Value);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task Pedido_cancelado_devolve_a_tentativa()
    {
        await using var factory = new JukerApiFactory(db);
        var limiter = new ObservedAttemptLimiter(factory.Time);
        factory.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IAttemptLimiter>(limiter)));
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var ana = await factory.OpenSessionAsync("ana", password);

        // Quando a página fecha cinco vezes, com a tentativa já reservada
        for (var time = 1; time <= 5; time++)
        {
            using var canceled = new CancellationTokenSource();
            limiter.OnReserved = _ => canceled.Cancel();
            await using var scope = factory.Services.CreateAsyncScope();
            var accounts = scope.ServiceProvider.GetRequiredService<IStaffAccounts>();
            var change = () => accounts.ChangePasswordAsync(ana.Staff, password, ana.Token, canceled.Token);
            await change.Should().ThrowAsync<OperationCanceledException>("o pedido {0} foi cancelado", time);
        }

        // Então a senha é a mesma, e ela ainda troca
        limiter.OnReserved = _ => { };
        (await factory.ChangePasswordAsync(ana.Staff, password, ana.Token)).Error.Should().BeNull("pedido cancelado não é senha errada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task Falha_do_banco_devolve_a_tentativa()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new JukerApiFactory(db);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var ana = await factory.OpenSessionAsync("ana", password);
        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;

        // Quando o banco recusa cinco trocas, porque as tabelas do módulo sumiram por um instante
        await ModuleTables.ExecuteAsync(connectionString, "ALTER SCHEMA venues RENAME TO venues_fora", ct);
        for (var time = 1; time <= 5; time++)
        {
            var change = () => factory.ChangePasswordAsync(ana.Staff, password, ana.Token);
            await change.Should().ThrowAsync<PostgresException>("o banco recusou a troca {0}", time);
        }

        await ModuleTables.ExecuteAsync(connectionString, "ALTER SCHEMA venues_fora RENAME TO venues", ct);

        // Então, com o banco de volta, ela troca
        (await factory.ChangePasswordAsync(ana.Staff, password, ana.Token)).Error.Should().BeNull("falha do banco não é senha errada");
    }
}
