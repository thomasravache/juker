using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Features.ListStaff;
using Juker.Modules.Venues.Features.SaveStaff;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

/// <summary>O texto de um comando pode ir parar num log ou numa exceção: a senha e o código da sessão não aparecem nele (SPEC-0040, SPEC-0051).</summary>
[Trait("Category", "Unit")]
public sealed class SecretsInTextTests
{
    // Palavras à toa, que não são segredo de ninguém.
    private const string Typed = "abacaxi";
    private const string Session = "jabuticaba";

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public void Trocar_a_senha_nao_mostra_a_atual_nem_o_codigo_da_sessao()
    {
        var text = TextOf("ChangePassword.ChangePasswordCommand", new StaffIdentity(Guid.Empty, new VenueId(Guid.Empty), "Ana"), Typed, Session);

        using var both = new AssertionScope();
        text.Contains(Typed, StringComparison.Ordinal).Should().BeFalse("a senha atual não aparece no texto do comando");
        text.Contains(Session, StringComparison.Ordinal).Should().BeFalse("o código da sessão não aparece no texto do comando");
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public void Entrar_nao_mostra_a_senha()
    {
        var text = TextOf("SignIn.SignInCommand", "ana", Typed, "rede");

        text.Contains(Typed, StringComparison.Ordinal).Should().BeFalse("a senha não aparece no texto do comando");
    }

    [Fact]
    [Trait("Spec", "SPEC-0051:CH-01")]
    public void A_sessao_da_equipe_nao_mostra_o_codigo()
    {
        var session = new StaffSession(new StaffIdentity(Guid.Empty, new VenueId(Guid.Empty), "Ana"), Session, DateTimeOffset.UnixEpoch);

        session.ToString().Contains(Session, StringComparison.Ordinal).Should().BeFalse("o código da sessão não aparece no texto dela");
    }

    [Fact]
    [Trait("Spec", "SPEC-0051:CH-01")]
    public void A_pessoa_salva_nao_mostra_a_senha_gerada()
    {
        var text = TextOf("SaveStaff.SavedStaff", StaffOutcome.Created, new StaffLine("ana", "Ana"), Typed);

        text.Contains(Typed, StringComparison.Ordinal).Should().BeFalse("a senha gerada não aparece no texto do resultado");
    }

    [Theory]
    [Trait("Spec", "SPEC-0051:CH-01")]
    [InlineData("FindStaffSession.FindStaffSessionQuery")]
    [InlineData("SignOut.SignOutCommand")]
    public void Procurar_a_sessao_e_sair_nao_mostram_o_codigo(string command)
    {
        TextOf(command, Session).Contains(Session, StringComparison.Ordinal).Should().BeFalse("o código da sessão não aparece no texto do comando");
    }

    // Os comandos são internos do módulo: só dá para criá-los pelo nome.
    private static string TextOf(string command, params object[] values)
    {
        var type = typeof(StaffPassword).Assembly.GetType($"Juker.Modules.Venues.Features.{command}", throwOnError: true)!;
        return Activator.CreateInstance(type, values)!.ToString()!;
    }
}
