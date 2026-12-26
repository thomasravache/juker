using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Rehearsal;

[Trait("Category", "Unit")]
public sealed class PageWeightTests
{
    private const string Site = "https://localhost:20443";

    [Fact]
    [Trait("Spec", "SPEC-0036:UT-01")]
    public void Entrada_no_limite_passa_e_um_byte_acima_mostra_o_total_o_limite_e_os_cinco_mais_pesados()
    {
        // Dado seis arquivos fora de ordem que somam o limite
        ReceivedFile[] files =
        [
            new($"{Site}/css/juker.css", 6_500),
            new($"{Site}/fonts/inter.woff2", 60_000),
            new($"{Site}/b/bar", 3_120),
            new($"{Site}/js/page.js", 3_500),
            new($"{Site}/fonts/oswald.woff2", 40_000),
            new($"{Site}/fundo.png", 20_000),
        ];

        // Quando a conta é feita, então passa
        PageWeight.OfEntry(files).Should().Be(new PageWeight(133_120, null));

        // E com um byte a mais falha, com os cinco mais pesados em ordem e sem o sexto
        files[2] = files[2] with { Bytes = 3_121 };
        var heavy = PageWeight.OfEntry(files);
        heavy.Total.Should().Be(133_121);
        ShouldTell(heavy.Problem, "133121", "133120", "inter.woff2", "oswald.woff2", "fundo.png", "juker.css", "page.js");
        heavy.Problem.Should().NotContain("/b/bar").And.ContainAll("60000", "40000", "20000", "6500", "3500");
    }

    [Fact]
    [Trait("Spec", "SPEC-0036:UT-01")]
    public void JavaScript_conta_cada_arquivo_uma_vez_e_so_os_js()
    {
        // Dado Entrar, Buscar e Fila, que carregam o mesmo page.js: na segunda ele veio do cache, e na terceira, de novo pela rede
        ReceivedFile[] files =
        [
            new($"{Site}/b/bar", 90_000),
            new($"{Site}/js/page.js", 10_000),
            new($"{Site}/js/pass.js", 5_000),
            new($"{Site}/b/bar/buscar?q=live.js", 90_000),
            new($"{Site}/js/page.js", 0),
            new($"{Site}/js/a.js", 7_000),
            new($"{Site}/js/b.js?v=2", 6_000),
            new($"{Site}/css/juker.css", 90_000),
            new($"{Site}/b/bar/fila", 90_000),
            new($"{Site}/js/page.js", 10_000),
            new($"{Site}/js/live.js", 4_000),
            new($"{Site}/js/c.js", 3_840),
        ];

        // Quando a conta é feita, então dá o limite e passa
        PageWeight.OfScripts(files).Should().Be(new PageWeight(35_840, null));

        // E com um byte a mais falha, com os cinco mais pesados em ordem, cada um uma vez
        files[^1] = files[^1] with { Bytes = 3_841 };
        var heavy = PageWeight.OfScripts(files);
        heavy.Total.Should().Be(35_841);
        ShouldTell(heavy.Problem, "35841", "35840", "page.js", "a.js", "b.js", "pass.js", "live.js");
        heavy.Problem.Should().NotContainAny("c.js", "juker.css", "/b/bar").And.Contain("page.js", Exactly.Once());
    }

    // O total e o limite na primeira linha, e um arquivo em cada uma das outras.
    private static void ShouldTell(string? problem, string total, string limit, params string[] heaviest)
    {
        problem.Should().NotBeNull();
        var lines = problem.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        lines[0].Should().ContainAll(total, limit);
        lines.Skip(1).Should().HaveCount(heaviest.Length);
        lines.Skip(1).Zip(heaviest).Should().OnlyContain(pair => pair.First.Contains(pair.Second, StringComparison.Ordinal));
    }
}
