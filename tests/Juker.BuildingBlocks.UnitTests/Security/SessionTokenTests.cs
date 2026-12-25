using System.Buffers.Text;
using System.Security.Claims;
using AwesomeAssertions;
using Juker.Infrastructure.Security;
using Juker.SharedKernel;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Security;

[Trait("Category", "Unit")]
public sealed class SessionTokenTests
{
    [Fact]
    [Trait("Spec", "SPEC-0009:UT-01")]
    public void Mil_codigos_tem_o_formato_do_contrato_e_nenhum_se_repete()
    {
        // Dado 1.000 códigos
        var tokens = Enumerable.Range(0, 1_000).Select(_ => SessionToken.Create()).ToList();

        // Então cada um tem 43 caracteres de base64url, que são 32 bytes, e nenhum se repete
        tokens.Should().AllSatisfy(token =>
        {
            token.Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
            Base64Url.DecodeFromChars(token).Should().HaveCount(32);
        });
        tokens.Should().OnlyHaveUniqueItems();

        // E cada um volta de dentro da identidade
        tokens.Should().AllSatisfy(token => AccessSession.TokenOf(AccessSession.FromToken(token)).Should().Be(token));
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-01")]
    public void Quem_nao_entrou_nao_tem_codigo()
    {
        // Dado quem não entrou, vazio como o ASP.NET o deixa, e alguém identificado por outro meio
        AccessSession.TokenOf(new ClaimsPrincipal()).Should().BeNull();
        AccessSession.TokenOf(new ClaimsPrincipal(new ClaimsIdentity())).Should().BeNull();
        AccessSession.TokenOf(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ana")], "outro"))).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-01")]
    public void Hash_e_o_SHA_256_do_texto_em_UTF_8() =>
        Convert.ToHexStringLower(SessionToken.Hash("abc")).Should().Be("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
}
