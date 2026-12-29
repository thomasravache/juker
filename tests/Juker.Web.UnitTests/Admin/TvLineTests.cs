using AwesomeAssertions;
using Juker.Modules.Playback.Contracts;
using Juker.Web.Admin;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A linha da TV, com o texto de cada situação.</summary>
[Trait("Category", "Unit")]
public sealed class TvLineTests : AdminTestContext
{
    private const string NoTv = "Nenhuma TV conectada. Abra juker.exemplo/tv no computador da TV e entre com o seu usuário e senha.";
    private const string TvOn = "TV ligada";
    private const string Lost = "TV sem sinal há";

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-01")]
    public void TV_ligada_mostra_so_isso_e_o_codigo()
    {
        var text = DrawFragment(Bar.Quiet).Text;

        text.Should().Contain(TvOn).And.Contain("Código da TV: 4821").And.NotContainAny("Nenhuma TV conectada", Lost);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(30)]
    [Trait("Spec", "SPEC-0023:UT-01")]
    public void Sem_TV_diz_onde_entrar_mesmo_que_uma_ja_tenha_falado(int? seenMinutesAgo)
    {
        var tv = Bar.TvOn with { Connected = false, Online = false, LastSeenAt = seenMinutesAgo is { } ago ? Bar.At.AddMinutes(-ago) : null };

        var text = DrawFragment(Bar.Quiet.WithTv(tv)).Text;

        text.Should().Contain(NoTv).And.Contain("Código da TV: 4821").And.NotContainAny(TvOn, Lost);
    }

    // Minutos completos, nunca menos de 1, e horas completas depois da primeira (SPEC-0049). Sem a hora da última batida, 1 min.
    [Theory]
    [InlineData(20, "1 min")]
    [InlineData(60, "1 min")]
    [InlineData(119, "1 min")]
    [InlineData(120, "2 min")]
    [InlineData(12 * 60, "12 min")]
    [InlineData((12 * 60) + 59, "12 min")]
    [InlineData(135 * 60, "2 h")]
    [InlineData(null, "1 min")]
    [Trait("Spec", "SPEC-0023:UT-01")]
    public void TV_calada_diz_ha_quanto_tempo(int? secondsAgo, string time)
    {
        PlayerStatus tv = Bar.TvOn with { Online = false, LastSeenAt = secondsAgo is { } ago ? Bar.At.AddSeconds(-ago) : null };

        var text = DrawFragment(Bar.Quiet.WithTv(tv)).Text;

        text.Should().Contain($"{Lost} {time}. Confira a internet do bar e se o computador da TV está ligado.")
            .And.Contain("Código da TV: 4821").And.NotContainAny(TvOn, "Nenhuma TV conectada");
    }

    [Theory]
    [InlineData("https://juker.exemplo", "outro.exemplo", "juker.exemplo")]
    [InlineData("https://juker.exemplo:8443", "outro.exemplo", "juker.exemplo:8443")]
    [InlineData(null, "localhost:5080", "localhost:5080")]
    [InlineData("", "localhost:5080", "localhost:5080")]
    [InlineData(null, "juker.exemplo", "juker.exemplo")]
    [Trait("Spec", "SPEC-0023:UT-01")]
    public void Endereco_e_o_publico_sem_https_ou_o_da_requisicao(string? publicUrl, string requested, string expected) =>
        NowModel.AddressOf(publicUrl, new HostString(requested)).Should().Be(expected);
}
