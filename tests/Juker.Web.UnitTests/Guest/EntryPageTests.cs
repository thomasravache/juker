using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>A tela Entrar, na primeira vez e depois de cada recusa (SPEC-0024, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class EntryPageTests : GuestTestContext
{
    private const string ComandaLabel = "Número da comanda";
    private const string CodeLabel = "Código da TV";
    private const string PassRead = "Código lido do QR Code";
    private const string Pass = "AbCdEfGhIjKlMnOpQr_-09";
    private const string Ended =
        "Sua entrada acabou e os pedidos saíram da fila. Digite a comanda e o código da TV para entrar de novo.";

    private static readonly Dictionary<string, (Error Refusal, string Field)> Refusals = new(StringComparer.Ordinal)
    {
        ["COMANDA_OUT_OF_RANGE"] = (new Error("COMANDA_OUT_OF_RANGE", "Comanda inválida. Confira o número na sua comanda.", ErrorType.Validation), ComandaLabel),
        ["DEVICE_COMANDA_LIMIT"] = (
            new Error(
                "DEVICE_COMANDA_LIMIT",
                "Este aparelho já trocou de comanda hoje. Entre com a comanda 13 ou peça pelo celular de outra pessoa.",
                ErrorType.BusinessRule),
            ComandaLabel),
        ["PIN_INVALID"] = (
            new Error("PIN_INVALID", "Código inválido ou vencido. Confira o código na TV ou peça à equipe do bar.", ErrorType.Unauthorized), CodeLabel),
        ["TOO_MANY_ATTEMPTS"] = (
            new Error("TOO_MANY_ATTEMPTS", "Muitas tentativas. Tente de novo em alguns minutos ou leia o QR Code da TV.", ErrorType.TooManyRequests), CodeLabel),
    };

    public static TheoryData<string> Codes => [.. Refusals.Keys];

    [Theory]
    [MemberData(nameof(Codes))]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void Cada_recusa_fica_ligada_ao_campo_dela_com_a_comanda_mantida_e_o_codigo_vazio(string code)
    {
        // Dado a comanda e o código que a pessoa digitou
        var (refusal, label) = Refusals[code];

        // Quando a tela volta com a recusa
        var screen = DrawEntry("12a", "4821", refusal);

        // Então o texto está ligado ao campo certo, e só a ele
        screen.DescriptionOf(screen.Field(label)).Should().Contain(refusal.Message);
        screen.Field(label).GetAttribute("aria-invalid").Should().Be("true");
        var other = screen.Field(label is ComandaLabel ? CodeLabel : ComandaLabel);
        screen.DescriptionOf(other).Should().NotContain(refusal.Message);
        other.HasAttribute("aria-invalid").Should().BeFalse();

        // E a comanda continua, o código não
        screen.Field(ComandaLabel).GetAttribute("value").Should().Be("12a");
        (screen.Field(CodeLabel).GetAttribute("value") ?? "").Should().BeEmpty();
        screen.Html.Should().NotContain("4821");
        screen.Text.Should().NotContain(PassRead);
    }

    [Theory]
    [InlineData("COMANDA_OUT_OF_RANGE", true)]
    [InlineData("DEVICE_COMANDA_LIMIT", true)]
    [InlineData("PIN_INVALID", false)]
    [InlineData("TOO_MANY_ATTEMPTS", false)]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void O_passe_do_QR_so_continua_em_erro_de_comanda(string code, bool isKept)
    {
        var screen = DrawEntry("301", Pass, Refusals[code].Refusal);

        var sent = screen.All("input[name='codigo']").Select(field => field.GetAttribute("value") ?? "");
        if (isKept)
        {
            sent.Should().Contain(Pass);
            screen.Text.Should().Contain(PassRead);
            screen.Buttons.Should().Contain("Digitar o código").And.Contain("Entrar");
        }
        else
        {
            sent.Should().OnlyContain(value => value.Length == 0);
            screen.Html.Should().NotContain(Pass);
            screen.Text.Should().NotContain(PassRead);
            screen.Field(CodeLabel).Should().NotBeNull();
        }
    }

    // O Firefox devolve ao recarregar o que o campo tinha, também no escondido e no desligado: iriam dois códigos.
    [Theory]
    [InlineData(null)]
    [InlineData(Pass)]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void O_navegador_nao_guarda_o_passe_nem_o_codigo(string? code)
    {
        var screen = DrawEntry("301", code, Refusals["COMANDA_OUT_OF_RANGE"].Refusal);

        screen.All("input[name='codigo']").Should().HaveCount(2)
            .And.OnlyContain(field => field.GetAttribute("autocomplete") == "off", "o digitado e o passe do QR Code vão no mesmo campo");
    }

    // 21, 23 e 22 com HTML: nenhum é um passe.
    [Theory]
    [InlineData("AbCdEfGhIjKlMnOpQr_-0")]
    [InlineData("AbCdEfGhIjKlMnOpQr_-091")]
    [InlineData("\"><b>AbCdEfGhIjKlM</b>")]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void O_que_nao_e_um_passe_nao_volta_para_a_tela(string code)
    {
        var screen = DrawEntry("301", code, Refusals["COMANDA_OUT_OF_RANGE"].Refusal);

        screen.All("input[name='codigo']").Should().NotBeEmpty().And.OnlyContain(field => string.IsNullOrEmpty(field.GetAttribute("value")));
        screen.Text.Should().NotContain(PassRead);
        screen.Html.Should().NotContain("AbCdEfGhIjKlM");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void O_bloqueio_aparece_no_alto_como_alerta_e_em_nenhum_campo()
    {
        var screen = DrawEntry("13", "4821", new Error("COMANDA_BLOCKED", GuestTexts.Blocked, ErrorType.Forbidden));

        screen.All("[role='alert']").Should().ContainSingle().Which.TextContent.Trim().Should().Be(GuestTexts.Blocked);
        screen.Text.IndexOf(GuestTexts.Blocked, StringComparison.Ordinal).Should().BeLessThan(screen.Text.IndexOf(ComandaLabel, StringComparison.Ordinal));
        screen.All("input[aria-invalid='true']").Should().BeEmpty();
        screen.Field(ComandaLabel).GetAttribute("value").Should().Be("13");
        (screen.Field(CodeLabel).GetAttribute("value") ?? "").Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void Na_primeira_vez_a_tela_vem_limpa_com_teclado_de_numero_e_sem_aviso()
    {
        var screen = DrawEntry();

        screen.Text.Should().ContainAll("Juker", "Bar do Rock", "Você escolhe o som da noite").And.NotContainAny(Ended, PassRead);
        screen.All("[role='alert'], [aria-invalid]").Should().BeEmpty();
        var (comanda, code) = (screen.Field(ComandaLabel), screen.Field(CodeLabel));
        (comanda.GetAttribute("name"), comanda.GetAttribute("inputmode"), comanda.GetAttribute("maxlength")).Should().Be(("comanda", "numeric", "5"));
        (code.GetAttribute("name"), code.GetAttribute("inputmode"), code.GetAttribute("maxlength")).Should().Be(("codigo", "numeric", "4"));

        var enter = screen.Button("Entrar");
        enter.HasAttribute("data-once").Should().BeTrue();
        GuestScreen.SendingOf(enter).Action.Should().BeOneOf("/b/rock", "");
        GuestScreen.SendingOf(enter).Fields.Keys.Should().Contain(["comanda", "codigo"]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void O_rodape_diz_o_que_e_guardado_e_leva_ao_aviso_e_aos_termos()
    {
        var screen = DrawEntry();

        screen.Text.Should().EndWith(
            "Sem cadastro e sem app. Guardamos o número da comanda, um código deste aparelho e as músicas pedidas, por até 30 dias, e o registro de "
            + "acesso, por 6 meses. Ao entrar, você concorda com o aviso de privacidade e com os Termos do YouTube.");
        LinkTo(screen, "aviso de privacidade").Should().Be("/privacidade");
        LinkTo(screen, "Termos do YouTube").Should().Be("https://www.youtube.com/t/terms");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-05")]
    public void Quem_perdeu_a_entrada_ve_o_aviso_e_o_nome_do_bar_sai_como_texto()
    {
        var screen = DrawEntry(hasEnded: true, venueName: "Bar <b>do</b> Zé & cia");

        screen.Text.Should().ContainAll(Ended, "Bar <b>do</b> Zé & cia");
        screen.Field(ComandaLabel).Should().NotBeNull();
    }

    private static string? LinkTo(GuestScreen screen, string name) =>
        screen.All("a").Should().ContainSingle(link => GuestScreen.TextOf(link) == name).Which.GetAttribute("href");
}
