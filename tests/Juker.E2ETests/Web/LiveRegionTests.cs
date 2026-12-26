using AwesomeAssertions;
using Juker.E2ETests.Pages.Live;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Web;

/// <summary>
/// O trecho ao vivo na página de exemplo, com o relógio do navegador parado. O estado do trecho é um só no servidor: cada
/// teste começa gravando o dele.
/// </summary>
[Trait("Category", "E2E")]
public sealed class LiveRegionTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string A = "Evidências";
    private const string B = "Boate Azul";
    private const string C = "Garçom";

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Texto_novo_entra_sozinho_com_a_rolagem_e_o_foco_no_lugar()
    {
        var live = await OpenAsync(A, height: 500);
        await Assertions.Expect(live.Shown(A)).ToBeVisibleAsync();

        // Dado o foco no botão do trecho, com a página rolada até o fim
        var id = await live.RegionButton.GetAttributeAsync("id");
        id.Should().NotBeNullOrEmpty("todo botão de um trecho tem id fixo");
        await live.MarkRegionAsync();
        await live.FocusRegionButtonOffScreenAsync();
        var scroll = await live.ScrollAsync();

        // Quando o estado muda e passam 4 s
        await live.SetStateAsync(B);
        await live.PassAsync(4_000);

        // Então o texto novo está lá, e o de antes não
        await Assertions.Expect(live.Region).ToContainTextAsync(B);
        await Assertions.Expect(live.Region).Not.ToContainTextAsync(A);

        // E o botão é outro, com o foco nele, e a página não rolou nem recarregou
        (await live.WasSwappedAsync()).Should().BeTrue();
        await Assertions.Expect(live.RegionButton).ToBeFocusedAsync();
        (await live.RegionButton.GetAttributeAsync("id")).Should().Be(id);
        (await live.ScrollAsync()).Should().Be(scroll);
        (await live.IsStillHereAsync()).Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Pergunta_a_cada_4_segundos_e_so_troca_o_que_mudou()
    {
        // Dado que a primeira resposta entra mesmo sendo igual
        var live = await OpenAsync(A);
        await live.MarkRegionAsync();
        await live.PassAsync(4_000);
        (await live.AnswerAsync()).Text.Should().Contain(A);
        (await live.WasSwappedAsync()).Should().BeTrue("a primeira resposta entra mesmo que pareça igual");

        // Quando não chegam a passar outros 4 s, então não pergunta de novo
        await live.MarkRegionAsync();
        var asked = await live.AskedAsync();
        await live.PassAsync(3_900);
        (await live.AskedAsync()).Should().Be(asked);

        // Quando passam, então pergunta uma vez, e a resposta igual não troca nada
        await live.PassAsync(100);
        (await live.AskedAsync()).Should().Be(asked + 1);
        (await live.AnswerAsync()).Text.Should().Contain(A);
        await live.AskAndWaitAsync();
        (await live.WasSwappedAsync()).Should().BeFalse("nada mudou");

        await live.SetStateAsync(B);
        await live.AskAndWaitAsync();
        (await live.WasSwappedAsync()).Should().BeTrue();
        await Assertions.Expect(live.Shown(B)).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Quem_escreve_fora_do_trecho_nao_segura_a_troca_nem_perde_o_foco()
    {
        var live = await OpenAsync(A);
        await live.Name.FillAsync("Ana");
        await live.MarkRegionAsync();

        await live.SetStateAsync(B);
        await live.AskAndWaitAsync();

        await Assertions.Expect(live.Shown(B)).ToBeVisibleAsync();
        (await live.WasSwappedAsync()).Should().BeTrue();
        await Assertions.Expect(live.Name).ToBeFocusedAsync();
        await Assertions.Expect(live.Name).ToHaveValueAsync("Ana");
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Com_a_pergunta_aberta_o_texto_novo_espera()
    {
        // Dado a pergunta aberta num trecho em dia
        var live = await OpenAsync(A);
        await live.AskAndWaitAsync();
        await live.MarkRegionAsync();
        await live.Remove.ClickAsync();
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();

        // Quando chega um texto novo, então ele fica de fora
        await live.SetStateAsync(B);
        await ShouldBeHeldAsync(live, B, A);
        await Assertions.Expect(live.Dialog).ToHaveAccessibleNameAsync($"Tirar “{A}” da lista?");

        // Quando a pergunta fecha, então ele entra na vez seguinte
        await live.Cancel.ClickAsync();
        await Assertions.Expect(live.Dialog).ToBeHiddenAsync();
        await ShouldEnterAsync(live, B, A);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Com_um_campo_do_trecho_em_foco_o_texto_novo_espera()
    {
        // Dado a pessoa escrevendo num campo do trecho
        var live = await OpenAsync(A);
        await live.AskAndWaitAsync();
        await live.MarkRegionAsync();
        await live.RegionField.FillAsync("abc");

        await live.SetStateAsync(B);
        await ShouldBeHeldAsync(live, B, A);
        await Assertions.Expect(live.RegionField).ToBeFocusedAsync();
        await Assertions.Expect(live.RegionField).ToHaveValueAsync("abc");

        // Quando ela sai do campo
        await live.RegionField.BlurAsync();
        await ShouldEnterAsync(live, B, A);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Com_um_envio_do_trecho_a_caminho_o_texto_novo_espera_o_botao_religar()
    {
        // Dado que a pessoa confirmou "Tirar", e o botão desligou
        var live = await OpenAsync(A);
        await live.AskAndWaitAsync();
        await live.MarkRegionAsync();
        await live.AnswerPostsWithNothingAsync();
        await live.PostAsync(live.RemoveAndConfirmAsync);
        await live.PassAsync(1);
        await Assertions.Expect(live.Remove).ToBeDisabledAsync();

        // Quando chega um texto novo antes dos 10 s, então ele fica de fora
        await live.SetStateAsync(B);
        await ShouldBeHeldAsync(live, B, A);

        // Quando o botão religa, então ele entra na vez seguinte
        await live.PassAsync(2_000);
        await Assertions.Expect(live.Remove).ToBeEnabledAsync();
        await ShouldEnterAsync(live, B, A);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Com_um_botao_do_trecho_apertado_o_texto_novo_espera_e_o_clique_vale()
    {
        // Dado um botão do trecho apertado, ainda não solto
        var live = await OpenAsync(A);
        await live.AskAndWaitAsync();
        await live.PressRegionButtonAsync();

        // Quando chega um texto novo, então ele fica de fora, e soltar o botão vale como clique
        await live.SetStateAsync(B);
        await ShouldBeHeldAsync(live, B, A);
        (await live.ReleaseAsync()).Should().Be(1, "o botão é o mesmo que a pessoa apertou");
        await ShouldEnterAsync(live, B, A);

        // E quem solta fora do botão desiste do clique, e a troca também entra
        await live.PressRegionButtonAsync();
        await live.MoveAwayAsync();
        (await live.ReleaseAsync()).Should().Be(0);
        await live.SetStateAsync(C);
        await ShouldEnterAsync(live, C, B);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Leitor_de_tela_ja_conhece_o_aviso_vazio_e_o_texto_entra_na_segunda_falha()
    {
        // Dado o aviso na árvore de acessibilidade desde o começo, sem texto: só assim o que entra depois é anunciado
        var live = await OpenAsync(A, status: 502);
        await Assertions.Expect(live.OfflineStatus).ToHaveCountAsync(1);
        (await live.OfflineStatus.InnerTextAsync()).Trim().Should().BeEmpty();

        await live.AskAndWaitAsync();
        (await live.OfflineStatus.InnerTextAsync()).Trim().Should().BeEmpty("uma falha só não avisa");

        // Quando vem a segunda, então ele ganha o texto, e some com a resposta boa
        await live.AskAndWaitAsync();
        (await live.OfflineStatus.InnerTextAsync()).Trim().Should().Be("Sem conexão. Tentando de novo…");
        await Assertions.Expect(live.OfflineStatus).ToHaveCountAsync(1);
        await live.SetStateAsync(A);
        await live.AskAndWaitAsync();
        (await live.OfflineStatus.InnerTextAsync()).Trim().Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Aba_escondida_nao_pergunta_e_quando_volta_pergunta_na_hora()
    {
        var live = await OpenAsync(A);
        await live.AskAndWaitAsync();
        await live.SetStateAsync(B);

        // Quando a aba fica 30 s escondida, então nenhuma pergunta sai
        await live.SetHiddenAsync(true);
        var asked = await live.AskedAsync();
        await live.PassAsync(30_000);
        (await live.AskedAsync()).Should().Be(asked);
        await Assertions.Expect(live.Region).Not.ToContainTextAsync(B);

        // Quando ela volta, então pergunta sem esperar os 4 s, uma vez só, e o texto novo entra
        await live.SetHiddenAsync(false);
        await live.PassAsync(1);
        (await live.AskedAsync()).Should().Be(asked + 1);
        (await live.AnswerAsync()).Text.Should().Contain(B);
        await Assertions.Expect(live.Shown(B)).ToBeVisibleAsync();

        // E continua perguntando
        await live.SetStateAsync(C);
        await ShouldEnterAsync(live, C, B);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Pagina_de_erro_nao_entra_e_so_a_segunda_falha_avisa()
    {
        var live = await OpenAsync(A);
        await live.AskAndWaitAsync();
        await live.MarkRegionAsync();
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();

        // Quando a resposta é um 502 com uma página HTML, então nada dela entra, e ainda não há aviso
        await live.SetStateAsync(B, 502);
        var error = await live.AskAndWaitAsync();
        error.Status.Should().Be(502);
        error.Text.Should().ContainEquivalentOf("<html");
        await ShouldBeUntouchedAsync(live);
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();

        // Quando a pergunta seguinte não tem rede, então o aviso aparece, e o trecho continua como estava
        await live.CutConnectionAsync();
        (await live.AskAndWaitAsync()).Status.Should().BeNull();
        await Assertions.Expect(live.OfflineNotice).ToBeVisibleAsync();
        await ShouldBeUntouchedAsync(live);

        // Quando a rede volta, então a primeira resposta boa tira o aviso e entra
        await live.RecoverConnectionAsync();
        await live.SetStateAsync(B);
        await ShouldEnterAsync(live, B, A);
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();

        // E a conta recomeçou: uma falha só não avisa
        await live.SetStateAsync(B, 500);
        (await live.AskAndWaitAsync()).Status.Should().Be(500);
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();
        await live.AskAndWaitAsync();
        await Assertions.Expect(live.OfflineNotice).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Sem_conexao_nenhum_formulario_sai_da_pagina()
    {
        // Dado a pergunta "Tirar" aberta quando a conexão cai
        var live = await OpenAsync(A);
        await live.Name.FillAsync("Ana");
        await live.Remove.ClickAsync();
        await Assertions.Expect(live.Dialog).ToBeVisibleAsync();
        await live.LoseConnectionAsync();

        // Quando a pessoa confirma, então nada sai
        await live.Confirm.ClickAsync();
        await live.PassAsync(100);
        if (await live.Dialog.IsVisibleAsync())
        {
            await live.Cancel.ClickAsync();
        }

        await ShouldStayAsync(live, live.Remove);

        // E nem começando de novo, nem pelo outro formulário
        await live.RemoveAndConfirmAsync();
        await live.PassAsync(100);
        if (await live.Dialog.IsVisibleAsync())
        {
            await live.Cancel.ClickAsync();
        }

        await ShouldStayAsync(live, live.Remove);
        await live.Send.ClickAsync();
        await live.PassAsync(100);
        await ShouldStayAsync(live, live.Send);
        await live.Name.PressAsync("Enter");
        await live.PassAsync(100);
        await ShouldStayAsync(live, live.Send);
        await Assertions.Expect(live.Name).ToHaveValueAsync("Ana");

        // Quando a conexão volta, então o aviso some e o envio sai
        await live.RecoverConnectionAsync();
        await live.AskAndWaitAsync();
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();
        (await live.IsStillHereAsync()).Should().BeTrue();
        var sent = await live.PostAsync(() => live.Send.ClickAsync());
        sent.PostData.Should().Contain("nome=Ana");
        live.Posts.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Aviso_fica_preso_no_alto_da_tela_sem_cobrir_o_titulo()
    {
        var live = await OpenAsync(A, height: 500);
        await live.LoseConnectionAsync();

        // Dado a página no começo, então o aviso está no alto, e o título, inteiro, fora dele
        await live.ScrollToTopAsync();
        var notice = (await live.OfflineNotice.BoundingBoxAsync())!;
        var title = (await live.Title.BoundingBoxAsync())!;
        notice.Y.Should().BeInRange(0, 24);
        (title.Y >= notice.Y + notice.Height || title.Y + title.Height <= notice.Y).Should().BeTrue(
            "o aviso vai de {0} a {1}, e o título começa em {2}", notice.Y, notice.Y + notice.Height, title.Y);

        // Quando a pessoa rola até o fim, então ele continua no alto da tela
        await live.ScrollToEndAsync();
        (await live.ScrollAsync()).Should().BePositive();
        var scrolled = (await live.OfflineNotice.BoundingBoxAsync())!;
        scrolled.Y.Should().BeInRange(0, 24);
        await Assertions.Expect(live.OfflineNotice).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Pergunta_parada_por_10_segundos_conta_como_falha()
    {
        // Dado uma falha
        var live = await OpenAsync(A, status: 500);
        (await live.AskAndWaitAsync()).Status.Should().Be(500);
        await live.HoldAnswersAsync();

        // Quando a pergunta seguinte fica parada, então não sai outra no lugar dela, e até 10 s ela não é falha
        await live.AskAsync();
        var asked = await live.AskedAsync();
        await live.PassAsync(9_900);
        (await live.AskedAsync()).Should().Be(asked, "é uma pergunta por vez");
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();

        // Quando dá 10 s, então ela conta como a segunda falha
        await live.PassAsync(100);
        (await live.AnswerAsync()).Status.Should().BeNull("o navegador desistiu dela");
        await Assertions.Expect(live.OfflineNotice).ToBeVisibleAsync();

        // E o trecho continua perguntando
        await live.AnswerAgainAsync();
        await live.SetStateAsync(B);
        await ShouldEnterAsync(live, B, A);
        await Assertions.Expect(live.OfflineNotice).ToBeHiddenAsync();
    }

    [Theory]
    [InlineData(303)]
    [InlineData(401)]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Acesso_que_acabou_abre_a_pagina_de_novo_por_GET(int status)
    {
        // Dado a página que voltou do envio com o erro
        var live = await OpenAsync(A);
        await live.PostAsync(() => live.Send.ClickAsync());
        await Assertions.Expect(live.NameRequired).ToBeVisibleAsync();
        await live.StayHereAsync();

        // Quando o trecho responde que o acesso acabou
        await live.SetStateAsync(A, status);
        var navigation = await live.AskAndNavigateAsync();

        // Então a página do trecho abre por GET, sem o erro do envio
        navigation.Method.Should().Be("GET");
        new Uri(navigation.Url).PathAndQuery.Should().Be("/_test/live");
        await Assertions.Expect(live.NameRequired).ToHaveCountAsync(0);
        await Assertions.Expect(live.Title).ToBeVisibleAsync();
        await live.WaitUntilReplacedAsync();
        live.Posts.Should().ContainSingle("o envio não se repete");
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Pagina_que_demora_a_abrir_de_novo_nao_comeca_outra_vez_sozinha()
    {
        // Dado o acesso que acabou e a página que demora a abrir
        var live = await OpenAsync(A);
        await live.SetStateAsync(A, 401);
        await live.NeverOpenAgainAsync();
        await live.AskAndNavigateAsync();
        var questions = live.Questions.Count;
        var openings = live.Openings.Count;

        // Quando passam mais de 4 s, então não sai outra pergunta nem outra navegação
        for (var turn = 0; turn < 3; turn++)
        {
            await live.PassAsync(4_000);
        }

        live.Openings.Should().HaveCount(openings);
        live.Questions.Should().HaveCount(questions);
        (await live.IsStillHereAsync()).Should().BeTrue("a página de antes ainda está na tela");

        // Quando a pessoa vai a outra aba e volta, então ele pergunta na hora: o trecho não morre
        await live.SetHiddenAsync(true);
        await live.SetHiddenAsync(false);
        await live.AnswerAsync();
        (await live.AskedAsync()).Should().Be(questions + 1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Endereco_com_interrogacao_vai_na_pergunta_e_na_pagina_que_abre_de_novo()
    {
        // Dado um trecho de endereço /trecho?novo=1
        var page = await browsers.NewGuestPageAsync(BrowserKind.Chromium);
        var live = new LivePage(page, app.HostUrl);
        await live.SetStateAsync(A, 401);
        await live.AddToRegionAddressAsync("?novo=1");
        await live.OpenAsync();

        // Quando o acesso acaba
        var navigation = await live.AskAndNavigateAsync();

        // Então a página abre com a mesma parte depois do ?
        live.Questions[0].Should().Be("/_test/live/trecho?novo=1");
        navigation.Method.Should().Be("GET");
        new Uri(navigation.Url).PathAndQuery.Should().Be("/_test/live?novo=1");
        await live.WaitUntilReplacedAsync();
        await Assertions.Expect(live.Title).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:E2E-01")]
    public async Task Ir_a_outra_aba_e_voltar_com_a_pergunta_a_caminho_nao_faz_outra()
    {
        // Dado uma pergunta sem resposta
        var live = await OpenAsync(A);
        await live.HoldAnswersAsync();
        await live.AskAsync();
        var asked = await live.AskedAsync();

        // Quando a pessoa troca de aba e volta, duas vezes, então não sai outra
        for (var turn = 0; turn < 2; turn++)
        {
            await live.SetHiddenAsync(true);
            await live.SetHiddenAsync(false);
        }

        await live.PassAsync(9_000);
        (await live.AskedAsync()).Should().Be(asked, "é uma pergunta por vez");

        // E, quando a parada desiste, o trecho segue com uma a cada 4 s
        await live.AnswerAgainAsync();
        await live.PassAsync(1_000);
        await live.SetStateAsync(B);
        await ShouldEnterAsync(live, B, A);
    }

    private async Task<LivePage> OpenAsync(string text, int height = 844, int status = 200)
    {
        var page = await browsers.NewGuestPageAsync(BrowserKind.Chromium);
        var live = new LivePage(page, app.HostUrl);
        await live.SetStateAsync(text, status);
        await page.SetViewportSizeAsync(390, height);
        await live.OpenAsync();
        return live;
    }

    /// <summary>A resposta nova chegou, duas vezes, e nada dela entrou.</summary>
    private static async Task ShouldBeHeldAsync(LivePage live, string arriving, string current)
    {
        for (var turn = 0; turn < 2; turn++)
        {
            var answer = await live.AskAndWaitAsync();
            answer.Status.Should().Be(200);
            answer.Text.Should().Contain(arriving, "a resposta nova chegou ao navegador");
            await Assertions.Expect(live.Region).ToContainTextAsync(current);
            await Assertions.Expect(live.Region).Not.ToContainTextAsync(arriving);
        }
    }

    /// <summary>A resposta da próxima pergunta entra.</summary>
    private static async Task ShouldEnterAsync(LivePage live, string arriving, string current)
    {
        (await live.AskAndWaitAsync()).Text.Should().Contain(arriving);
        await Assertions.Expect(live.Shown(arriving)).ToBeVisibleAsync();
        await Assertions.Expect(live.Region).Not.ToContainTextAsync(current);
        (await live.IsStillHereAsync()).Should().BeTrue("a página não recarregou");
    }

    private static async Task ShouldBeUntouchedAsync(LivePage live)
    {
        (await live.WasSwappedAsync()).Should().BeFalse();
        await Assertions.Expect(live.Shown(A)).ToBeVisibleAsync();
    }

    private static async Task ShouldStayAsync(LivePage live, ILocator button)
    {
        (await live.IsStillHereAsync()).Should().BeTrue("o navegador não pode trocar a tela pela página de erro dele");
        live.Posts.Should().BeEmpty();
        await Assertions.Expect(button).ToBeEnabledAsync();
        await Assertions.Expect(live.OfflineNotice).ToBeVisibleAsync();
    }
}
