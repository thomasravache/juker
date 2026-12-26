using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>"Já passaram": o que houve com cada pedido da comanda nesta noite (SPEC-0024, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class FinishedTests : GuestTestContext
{
    private const string Finished = "Já passaram";

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-03")]
    public void Cada_motivo_tem_o_proprio_texto_e_a_hora_e_a_do_bar()
    {
        var screen = DrawFragment(
            Night.Quiet,
            [
                Night.Finished("Evidências", FinishReason.Played, "01:14"),
                Night.Finished("Boate Azul", FinishReason.Skipped),
                Night.Finished("Fio de Cabelo", FinishReason.Removed),
                Night.Finished("Pense em Mim", FinishReason.Failed),
            ]);

        screen.Rows(Finished).Select(GuestScreen.TextOf).Should().SatisfyRespectively(
            played => played.Should().Contain("Evidências").And.EndWith("Tocou às 22h14."),
            skipped => skipped.Should().Contain("Boate Azul").And.EndWith("O bar pulou."),
            removed => removed.Should().Contain("Fio de Cabelo").And.EndWith("O bar tirou."),
            failed => failed.Should().Contain("Pense em Mim").And.EndWith("O vídeo não tocou. Pode pedir outra."));
    }

    [Theory]
    [InlineData("12:05", "America/Sao_Paulo", "Tocou às 9h05.")]
    [InlineData("03:00", "America/Sao_Paulo", "Tocou às 0h00.")]
    [InlineData("01:14", "America/Manaus", "Tocou às 21h14.")]
    [Trait("Spec", "SPEC-0024:UT-03")]
    public void A_hora_sai_sem_zero_na_frente_e_no_fuso_do_bar(string finishedAt, string timeZone, string expected)
    {
        var model = Night.Quiet with { Rules = Night.Quiet.Rules with { TimeZoneId = timeZone } };

        var screen = DrawFragment(model, [Night.Finished("Evidências", FinishReason.Played, finishedAt)]);

        screen.Text.Should().Contain(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-03")]
    public void Sao_no_maximo_cinco_na_ordem_em_que_chegam_e_sem_nenhum_a_parte_nao_aparece()
    {
        FinishedItem[] many = [.. Enumerable.Range(1, 7).Select(number => Night.Finished($"Música {number}", FinishReason.Played))];

        DrawFragment(Night.Quiet, many).Rows(Finished).Select(row => row.QuerySelector(".song-title")!.TextContent)
            .Should().Equal("Música 1", "Música 2", "Música 3", "Música 4", "Música 5");
        DrawFragment(Night.Quiet).FindSection(Finished).Should().BeNull();
        DrawFragment(Night.Quiet).FindSection("Suas músicas").Should().NotBeNull();
    }
}
