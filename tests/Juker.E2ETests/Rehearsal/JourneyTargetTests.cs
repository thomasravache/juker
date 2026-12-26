using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Rehearsal;

[Trait("Category", "Unit")]
public sealed class JourneyTargetTests
{
    private const string BaseUrl = "JUKER_E2E_BASE_URL";
    private const string Venue = "JUKER_E2E_VENUE";
    private const string User = "JUKER_E2E_USER";
    private const string Password = "JUKER_E2E_PASSWORD";

    [Fact]
    [Trait("Spec", "SPEC-0036:UT-02")]
    public void Sem_o_endereco_o_destino_e_o_AppHost_mesmo_com_as_outras_variaveis()
    {
        JourneyTarget.Read(Variables()).Should().BeNull();
        JourneyTarget.Read(Variables(Venue, User, Password)).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0036:UT-02")]
    public void Com_as_quatro_variaveis_o_destino_e_o_pacote()
    {
        var target = JourneyTarget.Read(Variables(BaseUrl, Venue, User, Password));

        target.Should().NotBeNull();
        target.Address.Should().Be(new Uri("https://localhost:20443"));
        (target.Venue, target.UserName, target.Password).Should().Be(("bar-abc", "gil-abc", "inventada"));
    }

    [Theory]
    [InlineData("Falta a variável JUKER_E2E_VENUE.", BaseUrl)]
    [InlineData("Falta a variável JUKER_E2E_VENUE.", BaseUrl, User, Password)]
    [InlineData("Falta a variável JUKER_E2E_USER.", BaseUrl, Venue)]
    [InlineData("Falta a variável JUKER_E2E_PASSWORD.", BaseUrl, Venue, User)]
    [Trait("Spec", "SPEC-0036:UT-02")]
    public void Com_o_endereco_e_sem_outra_variavel_o_erro_cita_a_primeira_que_faltou(string error, params string[] present)
    {
        var read = () => JourneyTarget.Read(Variables(present));

        read.Should().Throw<InvalidOperationException>().Which.Message.Should().Be(error);
    }

    [Fact]
    [Trait("Spec", "SPEC-0036:UT-02")]
    public void Medida_so_roda_com_o_endereco_definido()
    {
        JourneyTarget.MeasureSkipReason(Variables()).Should().Be("Só roda contra o pacote (JUKER_E2E_BASE_URL).");
        JourneyTarget.MeasureSkipReason(Variables(BaseUrl)).Should().BeNull();
    }

    [Theory]
    [InlineData("https://localhost:20443", true)]
    [InlineData("https://localhost", true)]
    [InlineData("https://localhost.exemplo", false)]
    [InlineData("https://juker.exemplo", false)]
    [InlineData("https://juker.exemplo/localhost", false)]
    [InlineData("https://localhost@juker.exemplo", false)]
    [InlineData("http://localhost:20443", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [Trait("Spec", "SPEC-0036:UT-02")]
    public void Certificado_interno_so_e_aceito_em_https_no_localhost(string? address, bool accepted)
    {
        JourneyTarget.AcceptsInternalCertificate(address).Should().Be(accepted);
    }

    private static Func<string, string?> Variables(params string[] present) => name => present.Contains(name, StringComparer.Ordinal)
        ? name switch
        {
            BaseUrl => "https://localhost:20443",
            Venue => "bar-abc",
            User => "gil-abc",
            Password => "inventada",
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "A jornada só lê quatro variáveis."),
        }
        : null;
}
