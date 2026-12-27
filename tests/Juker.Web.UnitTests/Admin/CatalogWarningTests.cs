using AngleSharp.Dom;
using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>O aviso da tela "Agora" quando o catálogo está sem conferência há mais de 7 dias (SPEC-0038, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class CatalogWarningTests : AdminTestContext
{
    private const string Unchecked = "que o catálogo não é conferido no YouTube";

    [Theory]
    [InlineData((7 * 24 * 60) + 1, "Faz 7 dias")]
    [InlineData((8 * 24 * 60) - 1, "Faz 7 dias")]
    [InlineData(45 * 24 * 60, "Faz 45 dias")]
    [Trait("Spec", "SPEC-0038:UT-05")]
    public void Com_mais_de_7_dias_diz_quantos_dias_completos_faz(int minutesAgo, string days)
    {
        var panel = DrawPage(Bar.Quiet, oldestCheck: Bar.At.AddMinutes(-minutesAgo));

        var warning = panel.All("[role='status']").Should().ContainSingle(element => IsWarning(element)).Subject;
        Panel.TextOf(warning).Should().Be($"{days} {Unchecked}. Avise quem instalou o Juker.");
        warning.ClassList.Should().Contain("notice-warning");
    }

    [Theory]
    [InlineData(7 * 24 * 60)]
    [InlineData(0)]
    [InlineData(null)]
    [Trait("Spec", "SPEC-0038:UT-05")]
    public void Com_7_dias_ou_menos_e_sem_musicas_nao_ha_aviso(int? minutesAgo)
    {
        DateTimeOffset? oldestCheck = minutesAgo is { } minutes ? Bar.At.AddMinutes(-minutes) : null;

        DrawPage(Bar.Quiet, oldestCheck: oldestCheck).Text.Should().Contain("TV ligada").And.NotContain(Unchecked);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-05")]
    public void Fica_abaixo_do_erro_e_logo_acima_do_trecho_ao_vivo()
    {
        var panel = DrawPage(Bar.Quiet, error: "Comanda inválida.", oldestCheck: Bar.At.AddDays(-8));

        var warning = panel.All("[role='status']").Should().ContainSingle(element => IsWarning(element)).Subject;
        warning.Closest("[data-live]").Should().BeNull("a troca do trecho apagaria o aviso");

        // "Sem conexão" é a primeira coisa do trecho, e só aparece quando a rede cai
        panel.Text.Should().Contain($"Comanda inválida. Faz 8 dias {Unchecked}. Avise quem instalou o Juker. Sem conexão.");
    }

    private static bool IsWarning(IElement element) => Panel.TextOf(element).Contains(Unchecked, StringComparison.Ordinal);
}
