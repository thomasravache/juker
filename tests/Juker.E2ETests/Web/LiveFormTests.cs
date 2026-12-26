using AwesomeAssertions;
using Juker.E2ETests.Pages.Live;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Web;

/// <summary>Os formulários e os componentes na página de exemplo, em 390×844.</summary>
[Trait("Category", "E2E")]
public sealed class LiveFormTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string A = "Evidências";

    // Cada componente da SPEC-0007 em cada tipo, pela classe que ele tem em juker.css.
    private static readonly string[] EveryKind =
    [
        "button.button-primary", "button.button-plain", "button.button-danger", "a.button",
        ".badge:not(.badge-primary, .badge-amber, .badge-green)", ".badge-primary", ".badge-amber", ".badge-green",
        ".notice:not(.notice-warning, .notice-error)", ".notice-warning", ".notice-error",
        ".field input", ".song > img", ".song > .icon",
    ];

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Formulario_vazio_volta_com_o_erro_ligado_ao_campo_e_com_nome_volta_limpo()
    {
        var live = await OpenAsync();

        await live.PostAsync(() => live.Send.ClickAsync());
        await Assertions.Expect(live.NameRequired).ToBeVisibleAsync();
        await Assertions.Expect(live.Name).ToHaveAccessibleDescriptionAsync("Preencha o nome.");
        await Assertions.Expect(live.Name).ToHaveAttributeAsync("aria-invalid", "true");

        // Quando vai com nome, pelo teclado
        await live.Name.FillAsync("Ana");
        var sent = await live.PostAsync(() => live.Name.PressAsync("Enter"));
        sent.PostData.Should().Contain("nome=Ana");
        await Assertions.Expect(live.NameRequired).ToHaveCountAsync(0);
        await Assertions.Expect(live.Title).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Toque_duplo_manda_um_envio_so_e_o_botao_religa_em_10_segundos()
    {
        // Dado o formulário preenchido, com um nome no botão, que só vai no envio se ele ainda estiver ligado
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();
        await live.Name.FillAsync("Ana");
        await live.Send.EvaluateAsync("button => { button.name = 'acao'; button.value = 'enviar'; }");

        // Quando a pessoa toca duas vezes e ainda aperta Enter, com o relógio parado
        var sent = await live.PostAsync(() => live.Send.DblClickAsync());
        await live.Name.PressAsync("Enter");

        // Então o botão desliga, e fica assim por 10 s
        await live.PassAsync(50);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();
        await live.Name.PressAsync("Enter");
        await live.PassAsync(9_900);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();
        await live.PassAsync(100);
        await Assertions.Expect(live.Send).ToBeEnabledAsync();

        // E saiu um POST só, com o que a pessoa escreveu e o nome do botão
        live.Posts.Should().ContainSingle();
        sent.PostData.Should().Contain("nome=Ana").And.Contain("acao=enviar");

        // E, com o botão religado, outro envio sai
        await live.PostAsync(() => live.Send.ClickAsync());
        live.Posts.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Quem_volta_pelo_historico_acha_o_botao_ligado()
    {
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();
        await live.Name.FillAsync("Ana");
        await live.PostAsync(() => live.Send.ClickAsync());
        await live.PassAsync(1);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();

        // Quando a página volta, antes dos 10 s
        await live.ComeBackByHistoryAsync();

        // Então o botão está ligado, e o envio sai
        await Assertions.Expect(live.Send).ToBeEnabledAsync();
        await live.PostAsync(() => live.Send.ClickAsync());
        live.Posts.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Pagina_que_termina_de_abrir_depois_do_toque_nao_solta_o_segundo()
    {
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();
        await live.Name.FillAsync("Ana");

        // Quando o navegador avisa que a página abriu entre dois toques, antes de o botão desligar, então o segundo não sai
        await live.PostAsync(async () => (await live.TapTwiceWhileOpeningAsync()).Should().Be(1));
        await live.PassAsync(1);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();

        // Quando o aviso chega depois, então o botão continua desligado até os 10 s, e nenhum toque sai
        await live.FinishOpeningAsync();
        await Assertions.Expect(live.Send).ToBeDisabledAsync();
        await live.Send.ClickAsync(new() { Force = true });
        await live.Name.PressAsync("Enter");
        await live.PassAsync(9_900);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();
        await live.PassAsync(99);
        await Assertions.Expect(live.Send).ToBeEnabledAsync();
        live.Posts.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Segundo_envio_depois_de_voltar_conta_os_proprios_10_segundos()
    {
        // Dado um envio e a volta pelo histórico
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();
        await live.Name.FillAsync("Ana");
        await live.PostAsync(() => live.Send.ClickAsync());
        await live.PassAsync(1);
        await live.ComeBackByHistoryAsync();

        // Quando outro envio sai aos 5 s
        await live.PassAsync(4_999);
        await live.PostAsync(() => live.Send.ClickAsync());
        await live.PassAsync(1);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();

        // Então, 10 s depois do primeiro, o botão continua desligado e nada sai
        await live.PassAsync(5_000);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();
        await live.Name.PressAsync("Enter");
        await live.PassAsync(4_900);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();
        live.Posts.Should().HaveCount(2);

        // E ele religa 10 s depois do segundo
        await live.PassAsync(99);
        await Assertions.Expect(live.Send).ToBeEnabledAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Envio_de_um_formulario_nao_segura_o_outro()
    {
        // Dado um formulário que acabou de sair
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();
        await live.Name.FillAsync("Ana");
        await live.PostAsync(() => live.Send.ClickAsync());
        await live.PassAsync(1);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();

        // Quando a pessoa usa o outro, então ele pergunta e sai
        await AskToRemoveAsync(live, byKeyboard: false);
        await live.WaitToAnswerAsync();
        await live.PostAsync(() => live.Confirm.ClickAsync());
        live.Posts.Should().HaveCount(2);

        // E cada botão conta o próprio tempo
        await live.PassAsync(1);
        await Assertions.Expect(live.Send).ToBeDisabledAsync();
        await Assertions.Expect(live.Remove).ToBeDisabledAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Cancelar_e_Esc_nao_enviam_e_Tirar_envia(bool byKeyboard)
    {
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();

        // Quando a pergunta abre e a pessoa desiste
        await AskToRemoveAsync(live, byKeyboard);
        await Assertions.Expect(live.Dialog).ToHaveAccessibleNameAsync($"Tirar “{A}” da lista?");
        if (byKeyboard)
        {
            await live.Dialog.PressAsync("Escape"); // vale desde o começo
        }
        else
        {
            await live.WaitToAnswerAsync();
            await live.Cancel.ClickAsync();
        }

        // Então nada sai e o botão continua ligado, agora e depois
        await Assertions.Expect(live.Dialog).ToBeHiddenAsync();
        await live.PassAsync(100);
        await Assertions.Expect(live.Remove).ToBeEnabledAsync();
        live.Posts.Should().BeEmpty();

        // Quando ela pede de novo e confirma
        await AskToRemoveAsync(live, byKeyboard);
        await live.WaitToAnswerAsync();
        live.Posts.Should().BeEmpty("abrir a pergunta não é envio");
        var sent = await live.PostAsync(() => byKeyboard ? live.Confirm.PressAsync("Enter") : live.Confirm.ClickAsync());

        // Então sai um envio, com o nome escondido, e só agora o botão desliga
        new Uri(sent.Url).AbsolutePath.Should().Be("/_test/live");
        sent.PostData.Should().MatchRegex("(^|&)nome=[^&]+");
        await Assertions.Expect(live.Dialog).ToBeHiddenAsync();
        await live.PassAsync(50);
        await Assertions.Expect(live.Remove).ToBeDisabledAsync();
        await live.PassAsync(9_950);
        await Assertions.Expect(live.Remove).ToBeEnabledAsync();
        live.Posts.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Tirar_do_trecho_ja_trocado_chega_ao_servidor_e_volta_para_a_pagina()
    {
        // Dado o formulário que veio na resposta do trecho, e não o da página
        var live = await OpenAsync();
        await live.MarkRegionAsync();
        await live.AskAndWaitAsync();
        (await live.WasSwappedAsync()).Should().BeTrue();

        // Quando a pessoa confirma, então ele vai para a página, e não para o endereço do trecho
        await AskToRemoveAsync(live, byKeyboard: false);
        await live.WaitToAnswerAsync();
        var sent = await live.PostAsync(() => live.Confirm.ClickAsync());
        new Uri(sent.Url).AbsolutePath.Should().Be("/_test/live");

        // Então o servidor aceitou: a página que abriu é outra, sem o erro do nome vazio
        await live.WaitUntilReplacedAsync();
        await Assertions.Expect(live.Title).ToBeVisibleAsync();
        await Assertions.Expect(live.NameRequired).ToHaveCountAsync(0);
        await Assertions.Expect(live.Remove).ToBeEnabledAsync();
        live.Posts.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Resposta_nos_primeiros_500_ms_da_pergunta_nao_vale(bool confirms)
    {
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();
        var answer = confirms ? live.Confirm : live.Cancel;

        // Quando a pessoa responde antes de dar tempo de ler, então a pergunta continua aberta e nada sai
        await AskToRemoveAsync(live, byKeyboard: false);
        await live.PassAsync(490);
        await answer.ClickAsync();
        await live.PassAsync(1);
        live.Posts.Should().BeEmpty();
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();

        // Quando ela responde depois, então vale
        await live.PassAsync(9);
        await answer.ClickAsync();
        await Assertions.Expect(live.Dialog).ToBeHiddenAsync();
        await live.PassAsync(1);
        live.Posts.Should().HaveCount(confirms ? 1 : 0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Toque_duplo_no_lugar_da_resposta_abre_a_pergunta_e_nao_confirma()
    {
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();

        await live.TapTwiceWhereTheAnswerAppearsAsync();
        await live.PassAsync(1);

        live.Posts.Should().BeEmpty();
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Enter_duas_vezes_no_campo_abre_a_pergunta_e_nao_confirma()
    {
        // Dado um formulário com campo e pergunta, como o de bloquear uma comanda
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();
        await live.AskBeforeSendingAsync();
        await live.Name.FillAsync("12");

        await live.PressEnterAsync();
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();
        await live.PressEnterAsync();
        await live.PassAsync(1);

        live.Posts.Should().BeEmpty();
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Pergunta_abre_com_o_foco_em_Cancelar_e_Enter_segurado_nunca_confirma()
    {
        var live = await OpenAsync();
        await live.AnswerPostsWithNothingAsync();

        // Quando a pessoa segura Enter no botão por mais tempo do que a pergunta leva para aceitar resposta
        await live.Remove.FocusAsync();
        await live.HoldEnterAsync(1_200);
        await live.PassAsync(1);
        live.Posts.Should().BeEmpty();

        // Então é porque o foco começa em "Cancelar"
        if (await live.Dialog.IsVisibleAsync())
        {
            await live.Dialog.PressAsync("Escape");
        }

        await AskToRemoveAsync(live, byKeyboard: true);
        await Assertions.Expect(live.Cancel).ToBeFocusedAsync();
    }

    [Theory]
    [InlineData("HTMLFormElement", "requestSubmit")] // iOS antes do 16
    [InlineData("HTMLDialogElement", "showModal")] // iOS antes do 15.4
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Navegador_antigo_envia_direto_e_uma_vez_so(string type, string function)
    {
        // Dado um navegador que não sabe perguntar, ou não sabe enviar depois da resposta
        var live = await OpenAsync(live => live.RemoveFromBrowserAsync(type, function));
        await live.AnswerPostsWithNothingAsync();

        // Quando a pessoa toca duas vezes em "Tirar", então sai um envio, sem pergunta
        var sent = await live.PostAsync(() => live.Remove.DblClickAsync());
        sent.PostData.Should().MatchRegex("(^|&)nome=[^&]+");
        await live.PassAsync(1);
        await Assertions.Expect(live.Dialog).ToBeHiddenAsync();
        live.Posts.Should().ContainSingle();

        // E, com o botão religado, o toque seguinte também envia
        await live.PassAsync(10_000);
        await live.PostAsync(() => live.Remove.ClickAsync());
        await Assertions.Expect(live.Dialog).ToBeHiddenAsync();
        live.Posts.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Navegador_que_nao_diz_qual_botao_enviou_tambem_segura_o_segundo_toque()
    {
        // Dado o iPhone de antes do iOS 15.4: sem pergunta e sem o botão no evento de envio
        var live = await OpenAsync(async live =>
        {
            await live.RemoveFromBrowserAsync("SubmitEvent", "submitter");
            await live.RemoveFromBrowserAsync("HTMLDialogElement", "showModal");
            await live.RemoveFromBrowserAsync("HTMLFormElement", "requestSubmit");
        });
        await live.AnswerPostsWithNothingAsync();

        // Quando o segundo toque vem com o primeiro envio já a caminho, então sai um só, e o botão desliga
        await live.PostAsync(() => live.Remove.ClickAsync());
        await live.Remove.ClickAsync(new() { Force = true });
        await live.PassAsync(1);
        live.Posts.Should().ContainSingle();
        await Assertions.Expect(live.Remove).ToBeDisabledAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Confirmacao_que_deu_erro_nao_faz_o_toque_seguinte_enviar_sem_perguntar()
    {
        // Dado uma confirmação que deu erro no navegador
        var live = await OpenAsync(live => live.FailFirstRequestSubmitAsync());
        await live.AnswerPostsWithNothingAsync();
        await AskToRemoveAsync(live, byKeyboard: false);
        await live.WaitToAnswerAsync();
        await live.Confirm.ClickAsync();
        await Assertions.Expect(live.Dialog).ToBeHiddenAsync();
        live.Posts.Should().BeEmpty("o erro foi no envio");

        // Quando a pessoa toca de novo, então a pergunta abre, e só a resposta envia
        await live.Remove.ClickAsync();
        await live.WaitToAnswerAsync();
        live.Posts.Should().BeEmpty("ela ainda não confirmou");
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();
        await live.PostAsync(() => live.Confirm.ClickAsync());
        live.Posts.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Navegador_que_nao_conhece_dialog_nao_mostra_a_pergunta_fechada()
    {
        var live = await OpenAsync(live => live.ForgetDialogElementAsync());

        await Assertions.Expect(live.UnknownDialog).ToHaveCountAsync(1);
        await Assertions.Expect(live.UnknownDialog).ToContainTextAsync($"Tirar “{A}” da lista?");
        await Assertions.Expect(live.UnknownDialog).ToBeHiddenAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Sem_JavaScript_o_botao_envia_direto()
    {
        // Dado o mesmo navegador com o JavaScript desligado
        var page = await browsers.NewGuestPageAsync(BrowserKind.Chromium);
        await using var context = await page.Context.Browser!.NewContextAsync(new()
        {
            JavaScriptEnabled = false,
            ViewportSize = new() { Width = 390, Height = 844 },
        });
        var live = new LivePage(await context.NewPageAsync(), app.HostUrl);
        await live.SetStateAsync(A);
        await live.OpenWithRunningClockAsync();
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();

        // Quando a pessoa toca em "Tirar", então o envio sai sem pergunta, e a página volta sem erro
        var sent = await live.PostAsync(() => live.Remove.ClickAsync());
        sent.PostData.Should().MatchRegex("(^|&)nome=[^&]+");
        await Assertions.Expect(live.Title).ToBeVisibleAsync();
        await Assertions.Expect(live.Dialog).ToHaveCountAsync(0);
        await Assertions.Expect(live.NameRequired).ToHaveCountAsync(0);

        // E o outro formulário também funciona
        await live.PostAsync(() => live.Send.ClickAsync());
        await Assertions.Expect(live.NameRequired).ToBeVisibleAsync();
        live.Posts.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Cada_componente_cabe_no_dedo_e_da_para_ler_com_a_pergunta_fechada_e_aberta()
    {
        // Dado a página com o relógio andando, porque o axe usa os temporizadores dela
        var page = await browsers.NewGuestPageAsync(BrowserKind.Chromium);
        var live = new LivePage(page, app.HostUrl);
        await live.SetStateAsync(A);
        await live.OpenWithRunningClockAsync();

        // Então cada componente está lá em cada tipo, e os tamanhos são os do contrato
        (await live.MissingAsync(EveryKind)).Should().BeEmpty("a página de exemplo mostra cada componente em cada tipo");
        (await live.SmallTargetsAsync()).Should().BeEmpty();
        (await live.SmallTextsAsync()).Should().BeEmpty();
        (await live.ThumbnailsAsync()).Should().Contain("img 96×54").And.Contain("svg 96×54")
            .And.OnlyContain(thumbnail => thumbnail.EndsWith(" 96×54", StringComparison.Ordinal));
        await browsers.AssertNoA11yViolationsAsync(page);

        // Quando a pergunta abre, então também
        await live.Remove.ClickAsync();
        await Assertions.Expect(live.Confirm).ToBeVisibleAsync();
        await Assertions.Expect(live.Cancel).ToBeVisibleAsync();
        (await live.SmallTargetsAsync()).Should().BeEmpty();
        (await live.SmallTextsAsync()).Should().BeEmpty();
        await browsers.AssertNoA11yViolationsAsync(page);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-02")]
    public async Task Atributo_hidden_esconde_qualquer_componente()
    {
        var live = await OpenAsync();
        (await live.MissingAsync(EveryKind)).Should().BeEmpty("sem os componentes na página, não há o que esconder");

        (await live.ClassesThatIgnoreHiddenAsync()).Should().BeEmpty();
    }

    private async Task<LivePage> OpenAsync(Func<LivePage, Task>? beforeOpening = null)
    {
        var live = new LivePage(await browsers.NewGuestPageAsync(BrowserKind.Chromium), app.HostUrl);
        await live.SetStateAsync(A);
        if (beforeOpening is not null)
        {
            await beforeOpening(live);
        }

        await live.OpenAsync();
        return live;
    }

    private static async Task AskToRemoveAsync(LivePage live, bool byKeyboard)
    {
        await (byKeyboard ? live.Remove.PressAsync("Enter") : live.Remove.ClickAsync());
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();
    }
}
