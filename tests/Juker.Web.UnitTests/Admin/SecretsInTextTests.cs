using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>O texto de um tipo pode ir parar num log: o código da TV não aparece nele, e continua na propriedade (SPEC-0052).</summary>
[Trait("Category", "Unit")]
public sealed class SecretsInTextTests
{
    [Fact]
    [Trait("Spec", "SPEC-0052:UT-01")]
    public void A_tela_Agora_so_mostra_o_nome_dela()
    {
        // Uma palavra à toa, que não é o código de nenhuma TV.
        const string Code = "jabuticaba";
        var now = Bar.Quiet with { TvCode = Code };

        using var both = new AssertionScope();
        now.ToString().Should().Be("NowModel", "o código da TV não aparece no texto da tela");
        now.TvCode.Should().Be(Code);
    }
}
