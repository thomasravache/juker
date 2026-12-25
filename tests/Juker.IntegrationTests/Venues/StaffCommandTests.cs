using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Venues;

[Trait("Category", "Integration")]
public sealed class StaffCommandTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0011:IT-05")]
    public async Task Senha_nova_encerra_as_sessoes_da_pessoa_e_so_as_dela()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado Beto com uma sessão e Ana com duas
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var beto = await factory.OpenSessionAsync("beto", await factory.CreateStaffAsync("rock", "beto", "Beto"));
        var oldPassword = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var tablet = await factory.OpenSessionAsync("ana", oldPassword);
        var phone = await factory.OpenSessionAsync("ana", oldPassword);
        (await factory.FindSessionAsync(tablet.Token)).Should().Be(tablet.Staff);
        (await factory.FindSessionAsync(phone.Token)).Should().Be(phone.Staff);

        // Quando a Ana recebe outra senha, com outro nome
        var output = await factory.RunOkAsync("staff", "--venue", "rock", "--user", "ana", "--name", "Ana Paula");
        var newPassword = VenuesShortcuts.ShownPassword(output);
        output.Should().Be(
            $"""
            Senha nova: ana (Ana Paula)
            Bar: Bar do Rock (rock)
            Senha: {newPassword}
            Painel: /admin/entrar

            Guarde a senha agora: ela não aparece de novo.
            Quem estava no painel com esse usuário precisa entrar de novo.
            """);

        // Então as duas sessões dela acabam e a do Beto continua
        (await factory.FindSessionAsync(tablet.Token)).Should().BeNull();
        (await factory.FindSessionAsync(phone.Token)).Should().BeNull();
        (await factory.FindSessionAsync(beto.Token)).Should().Be(beto.Staff);

        // E só a senha nova entra, com o nome novo e a mesma pessoa
        (await factory.SignInAsync("ana", oldPassword, "rede-a")).Error.Should().Be(StaffErrors.InvalidCredentials);
        var again = await factory.OpenSessionAsync("ana", newPassword);
        again.Staff.Should().Be(tablet.Staff with { Name = "Ana Paula" });

        // E o bar mostra a equipe em ordem de usuário, e não de cadastro
        (await factory.RunOkAsync("venue", "--slug", "rock")).Should().EndWith("\nEquipe: ana (Ana Paula), beto (Beto)");
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-05")]
    public async Task Entrada_que_ja_estava_em_curso_com_a_senha_velha_nao_sobrevive_a_troca()
    {
        var timeout = TimeSpan.FromSeconds(15);
        var ct = TestContext.Current.CancellationToken;
        var checks = new PasswordChecks();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(checks.Register);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var oldPassword = await factory.CreateStaffAsync("rock", "ana", "Ana");

        // Dado Ana entrando, parada no meio da conferência da senha
        var checking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var passwordChanged = new ManualResetEventSlim();
        checks.OnCheck = () =>
        {
            checking.TrySetResult();
            passwordChanged.Wait(timeout, ct).Should().BeTrue("a troca de senha não pode esperar pela entrada");
        };
        var signingIn = Task.Run(() => factory.SignInAsync("ana", oldPassword, "rede-a"), ct);
        await checking.Task.WaitAsync(timeout, ct);

        // Quando a senha é trocada nesse instante e a entrada termina
        await factory.RunOkAsync("staff", "--venue", "rock", "--user", "ana");
        passwordChanged.Set();
        var result = await signingIn;

        // Então a sessão aberta com a senha velha, se chegou a abrir, já não vale
        if (result.IsSuccess)
        {
            (await factory.FindSessionAsync(result.Value.Token)).Should().BeNull();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-05")]
    public async Task O_mesmo_comando_varias_vezes_ao_mesmo_tempo_cria_a_pessoa_uma_vez_so()
    {
        await using var factory = new JukerApiFactory(db);
        await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando o mesmo comando sai várias vezes no mesmo instante, com a Ana ainda por criar
        var outputs = await factory.RunTogetherAsync("staff", "--venue", "rock", "--user", "ana", "--name", "Ana");

        // Então um cria, os outros trocam a senha e só a última senha entra
        outputs.Should().ContainSingle(output => output.StartsWith("Usuário criado: ana (Ana)\n", StringComparison.Ordinal));
        outputs.Count(output => output.StartsWith("Senha nova: ana (Ana)\n", StringComparison.Ordinal)).Should().Be(outputs.Count - 1);
        var results = new List<Result<StaffSession>>();
        foreach (var output in outputs)
        {
            results.Add(await factory.SignInAsync("ana", VenuesShortcuts.ShownPassword(output), $"rede-{results.Count}"));
        }

        results.Should().ContainSingle(result => result.IsSuccess);
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-06")]
    public async Task Comando_recusado_nao_muda_nada_nem_mexe_na_equipe_de_outro_bar()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado Ana no Bar do Rock, com uma sessão, e o Bar do Samba sem equipe
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.CreateVenueAsync("samba", "Bar do Samba");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var session = await factory.OpenSessionAsync("ana", password);

        // Quando o comando é recusado, então o texto diz o motivo
        (await factory.RunRefusedAsync("staff", "--venue", "rock", "--user", "caio"))
            .Should().Be("Esse usuário ainda não existe. Para criar, informe --name.");
        (await factory.RunRefusedAsync("staff", "--venue", "nada", "--user", "ana", "--name", "Ana"))
            .Should().Be("Não achei esse bar.");
        (await factory.RunRefusedAsync("staff", "--venue", "rock", "--user", "An", "--name", "Ana"))
            .Should().Be("Usuário inválido: use de 3 a 40 letras minúsculas sem acento, números, ponto ou hífen.");
        (await factory.RunRefusedAsync("staff", "--venue", "samba", "--user", "ana", "--name", "Ana"))
            .Should().Be("Esse usuário já é de outro bar.");

        // E a senha, a sessão e as equipes continuam como estavam
        (await factory.FindSessionAsync(session.Token)).Should().Be(session.Staff);
        (await factory.OpenSessionAsync("ana", password)).Staff.Should().Be(session.Staff);
        (await factory.RunOkAsync("venue", "--slug", "rock")).Should().EndWith("\nEquipe: ana (Ana)");
        (await factory.RunOkAsync("venue", "--slug", "samba")).Should().EndWith("\nEquipe: ninguém ainda");

        // E, pelo próprio bar, a senha nova sai
        var output = await factory.RunOkAsync("staff", "--venue", "rock", "--user", "ana");
        output.Should().StartWith("Senha nova: ana (Ana)\n");
        (await factory.OpenSessionAsync("ana", VenuesShortcuts.ShownPassword(output))).Staff.Should().Be(session.Staff);
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-13")]
    public async Task Cada_entrada_devolve_o_proprio_bar_e_cada_bar_mostra_a_propria_equipe()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new JukerApiFactory(db);

        // Dado o Bar do Rock com Ana e o Bar do Samba com Bia
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        var anaPassword = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var biaPassword = await factory.CreateStaffAsync("samba", "bia", "Bia");

        // Quando as duas entram, até na mesma requisição, então cada sessão é do próprio bar
        await using var scope = factory.Services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<IStaffAccounts>();
        var ana = (await accounts.SignInAsync("ana", anaPassword, "rede-a", ct)).Value;
        var bia = (await accounts.SignInAsync("bia", biaPassword, "rede-a", ct)).Value;
        ana.Staff.Venue.Should().Be(rock.Id);
        bia.Staff.Venue.Should().Be(samba.Id);
        (await accounts.FindSessionAsync(ana.Token, ct)).Should().Be(ana.Staff);
        (await accounts.FindSessionAsync(bia.Token, ct)).Should().Be(bia.Staff);

        // E entrar não escolhe o bar da requisição
        scope.ServiceProvider.GetRequiredService<TenantScope>().VenueId.Should().BeNull();

        // E cada bar mostra só a própria equipe
        (await factory.RunOkAsync("venue", "--slug", "rock")).Should().EndWith("\nEquipe: ana (Ana)");
        (await factory.RunOkAsync("venue", "--slug", "samba")).Should().EndWith("\nEquipe: bia (Bia)");
    }
}
