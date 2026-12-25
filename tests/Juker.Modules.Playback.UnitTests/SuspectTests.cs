using AwesomeAssertions;
using Juker.Modules.Playback.Domain;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>A prova antes de tirar um vídeo do catálogo.</summary>
[Trait("Category", "Unit")]
public sealed class SuspectTests
{
    // Cada música da lista falha pelo motivo dito ou toca 5 s. Título repetido é outro pedido do mesmo vídeo.
    [Theory]
    [InlineData("A unavailable, B plays", "A")]
    [InlineData("A unavailable, B broken, C plays", "A")]
    [InlineData("A unavailable, B stalled 4.9, C plays", "A")]
    [InlineData("A unavailable, B unavailable, C unavailable, D plays", "")]
    [InlineData("A unavailable, A plays", "")]
    //// A que tocou deixa de ser suspeita: a música seguinte não a tira.
    [InlineData("A unavailable, A plays, B plays", "")]
    //// As três falhas esquecem todos os suspeitos, e a recusada depois delas também não vira um.
    [InlineData("A unavailable, B broken, C stalled, D plays", "")]
    [InlineData("A unavailable, B broken, C broken, D unavailable, E plays", "")]
    [InlineData("A broken, B broken, C unavailable, D plays, E plays", "")]
    //// Duas recusadas antes da prova saem as duas; a mesma recusada duas vezes sai uma vez.
    [InlineData("A unavailable, B unavailable, C plays", "A, B")]
    [InlineData("A unavailable, A unavailable, B plays", "A")]
    //// Se uma das recusadas é a que toca, só a outra sai.
    [InlineData("A unavailable, B unavailable, A plays", "B")]
    //// Defeito do player ou vídeo parado não é prova contra o vídeo.
    [InlineData("A broken, B stalled, C plays", "")]
    //// Depois de uma que tocou, a conta das falhas recomeça.
    [InlineData("A broken, B broken, C plays, D unavailable, E broken, F plays", "D")]
    [Trait("Spec", "SPEC-0020:UT-03")]
    public void So_sai_do_catalogo_o_video_recusado_com_prova(string songs, string expected)
    {
        var steps = songs.Split(", ").Select(song => song.Split(' ')).ToList();
        var bar = TvBar.Playing([.. steps.Select(step => step[0])]);
        foreach (var step in steps)
        {
            // Dado a música tocando, depois da espera do freio se ele ligou
            if (bar.Now is null)
            {
                bar.Advance(30);
                bar.Idle();
            }

            bar.Now!.Media.Title.Should().Be(step[0]);
            bar.Advance(5);
            switch (step[1])
            {
                case "plays":
                    bar.Play(5);
                    bar.Advance(2);
                    bar.Play(7);
                    bar.Beat(BeatState.Ended);
                    break;
                case "stalled" when step.Length == 3:
                    bar.Play(4.9);
                    bar.Fail(BeatFailure.Stalled, played: 4.9);
                    break;
                default:
                    bar.Fail(Enum.Parse<BeatFailure>(step[1], ignoreCase: true));
                    break;
            }
        }

        // Então só saem do catálogo os que têm prova, uma vez cada um
        string.Join(", ", bar.OffCatalog.Select(song => song.Title).Order(StringComparer.Ordinal)).Should().Be(expected);
    }
}
