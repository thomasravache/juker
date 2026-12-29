using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.Modules.Playback.Contracts;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>O texto de um tipo pode ir parar num log: o código da sessão da TV não aparece nele, e continua na propriedade (SPEC-0051).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0051:UT-02")]
public sealed class SecretsInTextTests
{
    [Fact]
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
}
