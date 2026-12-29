using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.Modules.Playback.Contracts;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>
/// O texto de um tipo pode ir parar num log: nem o código da sessão da TV nem o que ela mostra aparecem nele, e os dois continuam nas
/// propriedades (SPEC-0051, SPEC-0052).
/// </summary>
[Trait("Category", "Unit")]
public sealed class SecretsInTextTests
{
    [Fact]
    [Trait("Spec", "SPEC-0051:UT-02")]
    public void A_sessao_da_TV_nao_mostra_o_codigo()
    {
        // Uma palavra à toa, que não é segredo de ninguém.
        const string Token = "abacaxi";
        var tv = new TvIdentity(new VenueId(Guid.Empty));
        var session = new TvSession(tv, Token, DateTimeOffset.UnixEpoch);

        using var both = new AssertionScope();
        session.ToString().Contains(Token, StringComparison.Ordinal).Should().BeFalse("o código não aparece no texto da sessão");
        (session.Tv, session.Token, session.ExpiresAt).Should().Be((tv, Token, DateTimeOffset.UnixEpoch));
    }

    [Fact]
    [Trait("Spec", "SPEC-0052:UT-01")]
    public void A_resposta_da_batida_so_mostra_o_nome_dela()
    {
        // Uma palavra à toa, que não é o código de nenhuma TV.
        const string Code = "jabuticaba";

        // A resposta é interna do módulo: só dá para criá-la pelo nome.
        var type = typeof(PlaybackModule).Assembly.GetType("Juker.Modules.Playback.Features.Sync.SyncReply", throwOnError: true)!;
        var reply = Activator.CreateInstance(type)!;
        var code = type.GetProperty("Code")!;
        code.SetValue(reply, Code);

        using var both = new AssertionScope();
        reply.ToString().Should().Be("SyncReply", "o código da TV não aparece no texto da resposta");
        code.GetValue(reply).Should().Be(Code);
    }
}
