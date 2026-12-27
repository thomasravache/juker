using System.Text;
using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>O texto que a busca de karaokê manda ao YouTube (SPEC-0017, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class KaraokeTextTests
{
    [Theory]
    [InlineData("Evidências", "Evidências karaokê")]
    [InlineData("karaokezinho", "karaokezinho karaokê")]
    [InlineData("videokaraoke", "videokaraoke karaokê")]
    [InlineData("evidências kara oke", "evidências kara oke karaokê")]
    [Trait("Spec", "SPEC-0017:UT-02")]
    public void Sem_a_palavra_o_texto_ganha_karaoke_no_fim(string typed, string sent) => KaraokeText.Of(typed).Should().Be(sent);

    [Theory]
    [InlineData("evidencias karaoke")]
    [InlineData("KARAOKÊ evidências")]
    [InlineData("KARAOKE evidências")]
    [InlineData("evidências (karaokê)")]
    [InlineData("evidências-Karaokê!")]
    [InlineData("karaokê")]
    [Trait("Spec", "SPEC-0017:UT-02")]
    public void Com_a_palavra_escrita_de_qualquer_jeito_o_texto_fica_igual(string typed) => KaraokeText.Of(typed).Should().Be(typed);

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-02")]
    public void O_acento_separado_da_letra_tambem_conta_como_a_palavra()
    {
        // O teclado de alguns celulares manda o "ê" em dois caracteres
        var typed = "evidências karaokê".Normalize(NormalizationForm.FormD);

        KaraokeText.Of(typed).Should().Be(typed);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-02")]
    public void O_texto_de_80_letras_fica_inteiro_e_ainda_ganha_a_palavra()
    {
        var typed = new string('x', 80);

        KaraokeText.Of(typed).Should().Be($"{typed} karaokê");
    }
}
