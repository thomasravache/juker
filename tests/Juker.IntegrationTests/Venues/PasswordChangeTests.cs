using AwesomeAssertions;
using Juker.Infrastructure.Security;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
}
