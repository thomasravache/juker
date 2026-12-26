using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SheetSummaryTests
{
    [Fact]
    [Trait("Spec", "SPEC-0016:UT-03")]
    public void Motivos_vao_do_maior_numero_para_o_menor()
    {
        var leftOut = new Dictionary<LeftOutReason, int>
        {
            [LeftOutReason.Private] = 2,
            [LeftOutReason.NotPlayableOutside] = 8,
            [LeftOutReason.TooLong] = 3,
        };

        SheetSummary.Text(187, leftOut).Should().Be(
            "Escritas 187 músicas. Ficaram de fora 13: 8 sem permissão de tocar fora do YouTube, 3 acima de 10 min, 2 privadas.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:UT-03")]
    public void No_empate_vale_a_ordem_da_tabela_e_motivo_sem_video_nao_aparece()
    {
        // Dado os motivos fora da ordem da tabela, e um deles sem nenhum vídeo
        var leftOut = new Dictionary<LeftOutReason, int>
        {
            [LeftOutReason.MadeForKids] = 1,
            [LeftOutReason.LiveNow] = 0,
            [LeftOutReason.TooLong] = 2,
            [LeftOutReason.Private] = 1,
            [LeftOutReason.NotPlayableOutside] = 3,
        };

        SheetSummary.Text(45, leftOut).Should().Be(
            "Escritas 45 músicas. Ficaram de fora 7: 3 sem permissão de tocar fora do YouTube, 2 acima de 10 min, "
            + "1 privada, 1 feita para crianças.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:UT-03")]
    public void Empate_de_todos_segue_a_tabela()
    {
        var leftOut = Enum.GetValues<LeftOutReason>().Reverse().ToDictionary(reason => reason, _ => 2);

        SheetSummary.Text(2, leftOut).Should().Be(
            "Escritas 2 músicas. Ficaram de fora 12: 2 privadas, 2 sem permissão de tocar fora do YouTube, 2 bloqueadas no Brasil, "
            + "2 feitas para crianças, 2 ao vivo agora, 2 acima de 10 min.");
    }

    [Theory]
    [InlineData(1, "Escrita 1 música.")]
    [InlineData(187, "Escritas 187 músicas.")]
    [InlineData(0, "Escritas 0 músicas.")]
    [Trait("Spec", "SPEC-0016:UT-03")]
    public void Sem_nada_de_fora_sai_so_a_primeira_frase(int written, string expected) =>
        SheetSummary.Text(written, new Dictionary<LeftOutReason, int>()).Should().Be(expected);

    [Theory]
    [InlineData(LeftOutReason.Private, "1 privada")]
    [InlineData(LeftOutReason.NotPlayableOutside, "1 sem permissão de tocar fora do YouTube")]
    [InlineData(LeftOutReason.BlockedInBrazil, "1 bloqueada no Brasil")]
    [InlineData(LeftOutReason.MadeForKids, "1 feita para crianças")]
    [InlineData(LeftOutReason.LiveNow, "1 ao vivo agora")]
    [InlineData(LeftOutReason.TooLong, "1 acima de 10 min")]
    [Trait("Spec", "SPEC-0016:UT-03")]
    public void Com_um_a_frase_fica_no_singular(LeftOutReason reason, string expected) =>
        SheetSummary.Text(1, new Dictionary<LeftOutReason, int> { [reason] = 1 })
            .Should().Be($"Escrita 1 música. Ficou de fora 1: {expected}.");

    // As duas frases contam coisas diferentes: cada uma tem o seu singular.
    [Theory]
    [InlineData(0, 5, "Escritas 0 músicas. Ficaram de fora 5: 5 privadas.")]
    [InlineData(0, 1, "Escritas 0 músicas. Ficou de fora 1: 1 privada.")]
    [InlineData(1, 2, "Escrita 1 música. Ficaram de fora 2: 2 privadas.")]
    [Trait("Spec", "SPEC-0016:UT-03")]
    public void Cada_frase_tem_o_seu_singular(int written, int privateVideos, string expected) =>
        SheetSummary.Text(written, new Dictionary<LeftOutReason, int> { [LeftOutReason.Private] = privateVideos })
            .Should().Be(expected);
}
