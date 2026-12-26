using System.Collections.Concurrent;
using System.Net;
using AwesomeAssertions;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Live;

/// <summary>A página de exemplo do trecho ao vivo, em <c>/_test/live</c> (SPEC-0048).</summary>
internal sealed class LivePage : PageObject
{
    private const string Path = "/_test/live";
    private const string FragmentPath = Path + "/trecho";
    private const int EveryMilliseconds = 4_000;
    private const string Offline = "Sem conexão. Tentando de novo…";

    // Anota cada pergunta do trecho e a resposta que chegou, sem mudar nada para a página. É assim que o teste sabe que uma
    // resposta que não entrou foi mesmo recebida, e quando a pergunta saiu, com o relógio parado.
    private const string RecordAnswers =
        """
        (() => {
          const asks = window.__perguntas = [];
          const real = window.fetch;
          window.fetch = (input, init) => {
            const answer = real.call(window, input, init);
            if (String(input?.url ?? input).includes('/_test/live/trecho')) {
              const ask = { status: null, text: null, done: false };
              asks.push(ask);
              answer
                .then(async response => { ask.status = response.status; ask.text = await response.clone().text(); })
                .catch(() => {})
                .finally(() => { ask.done = true; });
            }
            return answer;
          };
        })();
        """;

    // Um evento de verdade, que o relógio parado não segura: dá a vez para a página terminar o que a resposta começou.
    private const string LetThePageWork =
        """
        async () => {
          for (let turn = 0; turn < 5; turn++) {
            await new Promise(next => {
              const channel = new MessageChannel();
              channel.port1.onmessage = next;
              channel.port2.postMessage(null);
            });
          }
        }
        """;

    private readonly Uri _address;
    private readonly ConcurrentQueue<string> _posts = new();
    private readonly ConcurrentQueue<string> _questions = new();
    private readonly ConcurrentQueue<string> _openings = new();

    public LivePage(IPage page, Uri hostUrl)
        : base(page)
    {
        _address = new Uri(hostUrl, Path);
        page.Request += (_, request) =>
        {
            if (string.Equals(request.Method, "POST", StringComparison.Ordinal))
            {
                _posts.Enqueue(request.PostData ?? string.Empty);
            }
            else if (IsFragment(request.Url))
            {
                _questions.Enqueue(new Uri(request.Url).PathAndQuery);
            }
            else if (request.IsNavigationRequest)
            {
                _openings.Enqueue(new Uri(request.Url).PathAndQuery);
            }
        };
    }

    /// <summary>O corpo de cada POST que saiu da página, na ordem.</summary>
    public IReadOnlyList<string> Posts => [.. _posts];

    /// <summary>O endereço de cada pergunta do trecho, na ordem. Dá para ler mesmo com a página trocando.</summary>
    public IReadOnlyList<string> Questions => [.. _questions];

    /// <summary>O endereço de cada abertura de página por GET, na ordem, com a do próprio teste.</summary>
    public IReadOnlyList<string> Openings => [.. _openings];

    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Exemplo", Exact = true });

    /// <summary>O aviso de conexão, como se vê: a caixa com o texto.</summary>
    public ILocator OfflineNotice => Page.Locator(".notice-warning").Filter(new() { HasText = Offline });

    /// <summary>O mesmo aviso para o leitor de tela: quem anuncia o texto quando ele entra. Só acha o que está na árvore dele.</summary>
    public ILocator OfflineStatus => Page.GetByRole(AriaRole.Status).Filter(new() { HasText = Offline });

    /// <summary>
    /// O trecho: o elemento que leva o endereço dele num atributo, qualquer que seja o nome do atributo. Fora os formulários,
    /// porque o Razor dá o endereço de quem os desenhou ao que não tem <c>action</c>.
    /// </summary>
    public ILocator Region => Page.Locator($"xpath=//*[@*='{FragmentPath}' and not(self::form)]");

    /// <summary>O campo de dentro do trecho.</summary>
    public ILocator RegionField => Region.GetByRole(AriaRole.Textbox);

    /// <summary>O botão de dentro do trecho que não é o do formulário.</summary>
    public ILocator RegionButton => Region.GetByRole(AriaRole.Button).Filter(new() { HasNotText = "Tirar" });

    /// <summary>O botão do formulário de dentro do trecho. Com a pergunta aberta, use <see cref="Confirm"/>.</summary>
    public ILocator Remove => Region.GetByRole(AriaRole.Button, new() { Name = "Tirar", Exact = true });

    public ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    public ILocator Confirm => Dialog.GetByRole(AriaRole.Button, new() { Name = "Tirar", Exact = true });

    public ILocator Cancel => Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancelar", Exact = true });

    public ILocator Name => Form.GetByLabel("Nome", new() { Exact = true });

    public ILocator Send => Form.GetByRole(AriaRole.Button, new() { Name = "Enviar", Exact = true });

    public ILocator NameRequired => Form.GetByText("Preencha o nome.", new() { Exact = true });

    private ILocator Form => Page.Locator("form").Filter(new() { Has = Page.GetByRole(AriaRole.Button, new() { Name = "Enviar", Exact = true }) });

    /// <summary>O texto dentro do trecho, à vista.</summary>
    public ILocator Shown(string text) => Region.GetByText(text).Filter(new() { Visible = true }).First;

    /// <summary>Grava o que o trecho responde dali em diante (<c>POST /_test/live/estado</c>).</summary>
    public async Task SetStateAsync(string text, int status = 200)
    {
        var response = await Page.APIRequest.PostAsync($"{_address}/estado", new() { DataObject = new { text, status } });
        await using (response)
        {
            response.Ok.Should().BeTrue("POST {0}/estado grava o estado, e respondeu {1}", Path, response.Status);
        }
    }

    /// <summary>Abre a página com o relógio do navegador parado: dali em diante ele só anda quando o teste manda.</summary>
    public async Task OpenAsync()
    {
        await Page.Clock.InstallAsync(new() { TimeDate = new DateTime(2030, 1, 1, 20, 0, 0, DateTimeKind.Utc) });
        await Page.Clock.PauseAtAsync(new DateTime(2030, 1, 1, 20, 0, 1, DateTimeKind.Utc));
        await Page.AddInitScriptAsync(RecordAnswers);
        await OpenWithRunningClockAsync();
        await StayHereAsync();
    }

    /// <summary>Abre a página com o relógio andando, para quem precisa dele (o axe) ou não tem JavaScript.</summary>
    public async Task OpenWithRunningClockAsync()
    {
        var response = await Page.GotoAsync(_address.ToString());
        response!.Status.Should().Be(200, "{0} existe no ambiente E2E", Path);
        await Assertions.Expect(Title).ToBeVisibleAsync();
    }

    /// <summary>Anda o relógio do navegador.</summary>
    public async Task PassAsync(int milliseconds)
    {
        await Page.Clock.RunForAsync(milliseconds);
        await Page.EvaluateAsync(LetThePageWork);
    }

    /// <summary>Quantas perguntas o trecho já fez.</summary>
    public Task<int> AskedAsync() => Page.EvaluateAsync<int>("() => window.__perguntas.length");

    /// <summary>
    /// Espera a resposta da última pergunta chegar, em tempo real, e a página terminar de tratá-la. O relógio não anda no meio:
    /// a pergunta desiste em 10 s dele.
    /// </summary>
    public async Task<LiveAnswer> AnswerAsync()
    {
        await Page.WaitForFunctionAsync("() => window.__perguntas.length > 0 && window.__perguntas.every(ask => ask.done)");
        await Page.EvaluateAsync(LetThePageWork);
        var answer = await Page.EvaluateAsync<LiveAnswer>("() => { const { status, text } = window.__perguntas.at(-1); return { status, text }; }");
        answer.Text = WebUtility.HtmlDecode(answer.Text);
        return answer;
    }

    /// <summary>Anda o relógio até sair a próxima pergunta, sem esperar a resposta.</summary>
    public async Task AskAsync()
    {
        var before = await AskedAsync();
        if (before > 0)
        {
            await AnswerAsync();
        }

        // Uma vez basta; a segunda é para a página que ainda não tinha marcado a próxima pergunta quando o relógio andou.
        for (var turn = 0; turn < 3 && await AskedAsync() == before; turn++)
        {
            await PassAsync(EveryMilliseconds);
        }

        (await AskedAsync()).Should().Be(before + 1, "o trecho pergunta a cada 4 s, uma vez");
    }

    /// <summary>Anda o relógio até a próxima pergunta e devolve o que o navegador recebeu.</summary>
    public async Task<LiveAnswer> AskAndWaitAsync()
    {
        await AskAsync();
        return await AnswerAsync();
    }

    /// <summary>Duas falhas seguidas, sem rede: o aviso aparece.</summary>
    public async Task LoseConnectionAsync()
    {
        await CutConnectionAsync();
        for (var failure = 0; failure < 2; failure++)
        {
            (await AskAndWaitAsync()).Status.Should().BeNull("não há rede");
        }

        await Assertions.Expect(OfflineNotice).ToBeVisibleAsync();
    }

    public Task CutConnectionAsync() => Page.Context.SetOfflineAsync(true);

    public Task RecoverConnectionAsync() => Page.Context.SetOfflineAsync(false);

    /// <summary>Daqui em diante as perguntas ficam sem resposta, até <see cref="AnswerAgainAsync"/>.</summary>
    public Task HoldAnswersAsync() => Page.RouteAsync(IsFragment, _ => Task.CompletedTask);

    public Task AnswerAgainAsync() => Page.UnrouteAsync(IsFragment);

    /// <summary>Responde todo envio com 204, para a página não sair do lugar.</summary>
    public Task AnswerPostsWithNothingAsync() => AnswerWithNothingAsync("POST");

    /// <summary>
    /// Daqui em diante a página não chega a abrir: para a que está na tela, é igual a uma que demora. Com a resposta presa, o
    /// Playwright não conseguiria mais andar o relógio nem ler a página.
    /// </summary>
    public Task NeverOpenAgainAsync() => AnswerWithNothingAsync("GET");

    /// <summary>Faz o que manda o formulário e espera o POST sair; devolve o pedido.</summary>
    public async Task<IRequest> PostAsync(Func<Task> action)
    {
        try
        {
            return await Page.RunAndWaitForRequestAsync(
                action, request => string.Equals(request.Method, "POST", StringComparison.Ordinal), new() { Timeout = 5_000 });
        }
        catch (TimeoutException timeout)
        {
            throw new InvalidOperationException("O envio não saiu da página em 5 s.", timeout);
        }
    }

    /// <summary>Anda o relógio até a pergunta que faz a página abrir de novo e devolve o pedido da navegação.</summary>
    public async Task<IRequest> AskAndNavigateAsync()
    {
        // Só o relógio: qualquer script a mais cairia no meio da troca de página
        await Page.WaitForLoadStateAsync();
        return await Page.RunAndWaitForRequestAsync(
            () => Page.Clock.RunForAsync(EveryMilliseconds), request => request.IsNavigationRequest);
    }

    /// <summary>
    /// Troca, no HTML que chega ao navegador, o endereço do trecho por outro com esta parte depois do <c>?</c>: a página de
    /// exemplo não tem nenhuma.
    /// </summary>
    public Task AddToRegionAddressAsync(string query) => RewriteAsync(
        html => html.Replace($"=\"{FragmentPath}\"", $"=\"{FragmentPath}{query}\"", StringComparison.Ordinal));

    /// <summary>
    /// Troca o nome do elemento <c>dialog</c>, no HTML que chega ao navegador, por um que ele não conhece: é como o navegador
    /// antigo vê a pergunta, sem a regra dele que a esconde.
    /// </summary>
    public Task ForgetDialogElementAsync() => RewriteAsync(html => html
        .Replace("<dialog ", "<desconhecido ", StringComparison.Ordinal)
        .Replace("</dialog>", "</desconhecido>", StringComparison.Ordinal));

    /// <summary>A pergunta que o navegador não conhece como diálogo.</summary>
    public ILocator UnknownDialog => Page.Locator("desconhecido");

    /// <summary>Anda o relógio até a pergunta que acabou de abrir aceitar resposta.</summary>
    public Task WaitToAnswerAsync() => PassAsync(500);

    /// <summary>Toca em "Tirar" e confirma, se a pergunta abrir.</summary>
    public async Task RemoveAndConfirmAsync()
    {
        await Remove.ClickAsync();
        if (await Dialog.IsVisibleAsync())
        {
            await WaitToAnswerAsync();
            await Confirm.ClickAsync();
        }
    }

    /// <summary>
    /// Toca duas vezes no mesmo ponto, com o "Tirar" da linha posto onde o "Tirar" da pergunta aparece: numa lista comprida,
    /// alguma linha sempre está ali.
    /// </summary>
    public async Task TapTwiceWhereTheAnswerAppearsAsync()
    {
        await Remove.ClickAsync();
        var box = (await Confirm.BoundingBoxAsync())!;
        await Dialog.PressAsync("Escape");
        await Assertions.Expect(Dialog).ToBeHiddenAsync();
        var isThere = await Remove.EvaluateAsync<bool>(
            """
            (button, { x, y, width, height }) => {
              Object.assign(button.style, { position: 'fixed', left: `${x}px`, top: `${y}px`, width: `${width}px`, height: `${height}px` });
              return button.contains(document.elementFromPoint(x + width / 2, y + height / 2));
            }
            """,
            new { x = (double)box.X, y = (double)box.Y, width = (double)box.Width, height = (double)box.Height });
        isThere.Should().BeTrue("o primeiro toque é no botão da linha");
        await Page.Mouse.DblClickAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }

    /// <summary>Aperta Enter onde o foco estiver.</summary>
    public Task PressEnterAsync() => Page.Keyboard.PressAsync("Enter");

    /// <summary>Segura Enter onde o foco estiver, com a repetição do teclado a cada 100 ms.</summary>
    public async Task HoldEnterAsync(int milliseconds)
    {
        await Page.Keyboard.DownAsync("Enter");
        for (var passed = 0; passed < milliseconds; passed += 100)
        {
            await PassAsync(100);
            await Page.Keyboard.DownAsync("Enter");
        }

        await Page.Keyboard.UpAsync("Enter");
    }

    /// <summary>Faz o formulário "Enviar" perguntar antes, com a pergunta que já existe na página.</summary>
    public Task AskBeforeSendingAsync() => Form.EvaluateAsync(
        "form => { form.dataset.confirm = document.querySelector('dialog').id; }");

    /// <summary>Tira do navegador uma função que os antigos não têm. Antes de abrir a página.</summary>
    public Task RemoveFromBrowserAsync(string type, string function) =>
        Page.AddInitScriptAsync($"delete {type}.prototype.{function};");

    /// <summary>Faz a primeira chamada de <c>requestSubmit</c> dar erro; as outras funcionam. Antes de abrir a página.</summary>
    public Task FailFirstRequestSubmitAsync() => Page.AddInitScriptAsync(
        """
        (() => {
          const real = HTMLFormElement.prototype.requestSubmit;
          HTMLFormElement.prototype.requestSubmit = () => {
            HTMLFormElement.prototype.requestSubmit = real;
            throw new Error('requestSubmit falhou, de propósito');
          };
        })();
        """);

    /// <summary>Aperta o botão do trecho sem soltar, e passa a contar os cliques dele.</summary>
    public async Task PressRegionButtonAsync()
    {
        await RegionButton.EvaluateAsync(
            "button => { window.__cliques = 0; button.addEventListener('click', () => { window.__cliques++; }); }");
        await RegionButton.HoverAsync();
        await Page.Mouse.DownAsync();
    }

    /// <summary>Solta o botão do mouse onde ele está; devolve quantos cliques o botão do trecho recebeu.</summary>
    public async Task<int> ReleaseAsync()
    {
        await Page.Mouse.UpAsync();
        return await Page.EvaluateAsync<int>("() => window.__cliques");
    }

    /// <summary>Leva o mouse, como estiver, para fora do trecho.</summary>
    public Task MoveAwayAsync() => Page.Mouse.MoveAsync(1, 1);

    /// <summary>Finge que a pessoa trocou de aba ou voltou.</summary>
    public Task SetHiddenAsync(bool hidden) => Page.EvaluateAsync(
        """
        hidden => {
          Object.defineProperty(document, 'hidden', { configurable: true, get: () => hidden });
          Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => hidden ? 'hidden' : 'visible' });
          document.dispatchEvent(new Event('visibilitychange'));
        }
        """,
        hidden);

    /// <summary>O navegador voltou a esta página pelo histórico, com ela como estava.</summary>
    public Task ComeBackByHistoryAsync() => Page.EvaluateAsync(
        "() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }))");

    /// <summary>O navegador terminou de abrir a página: o mesmo evento da volta pelo histórico, sem ser uma volta.</summary>
    public Task FinishOpeningAsync() => Page.EvaluateAsync(
        "() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: false }))");

    /// <summary>
    /// Toca em "Enviar", termina de abrir a página e toca de novo; devolve quantos envios não foram barrados. É um script só
    /// porque, mesmo com o relógio parado, um <c>setTimeout(0)</c> às vezes dispara entre dois comandos do Playwright.
    /// </summary>
    public Task<int> TapTwiceWhileOpeningAsync() => Send.EvaluateAsync<int>(
        """
        button => {
          let leaving = 0;
          const count = event => { leaving += event.defaultPrevented ? 0 : 1; };
          window.addEventListener('submit', count);
          button.click();
          window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: false }));
          button.click();
          window.removeEventListener('submit', count);
          return leaving;
        }
        """);

    /// <summary>Marca a página que está aberta, para <see cref="IsStillHereAsync"/>.</summary>
    public Task StayHereAsync() => Page.EvaluateAsync("() => { window.__mesmaPagina = true; }");

    /// <summary>Se a página é a mesma: não recarregou nem virou a de erro do navegador.</summary>
    public Task<bool> IsStillHereAsync() => Page.EvaluateAsync<bool>("() => window.__mesmaPagina === true");

    /// <summary>Espera outra página tomar o lugar da marcada.</summary>
    public Task WaitUntilReplacedAsync() => Page.WaitForFunctionAsync("() => window.__mesmaPagina !== true");

    /// <summary>Marca o botão de dentro do trecho, para <see cref="WasSwappedAsync"/>.</summary>
    public Task MarkRegionAsync() => RegionButton.EvaluateAsync("button => { button.antigo = true; }");

    /// <summary>Se o que estava no trecho na hora da marca já foi trocado, mesmo por um HTML igual.</summary>
    public Task<bool> WasSwappedAsync() => RegionButton.EvaluateAsync<bool>("button => button.antigo !== true");

    /// <summary>Focaliza o botão do trecho e rola a página até o fim: ele sai da tela.</summary>
    public async Task FocusRegionButtonOffScreenAsync()
    {
        var isOffScreen = await RegionButton.EvaluateAsync<bool>(
            """
            element => {
              element.focus({ preventScroll: true });
              window.scrollTo(0, document.documentElement.scrollHeight);
              return window.scrollY > 0 && element.getBoundingClientRect().bottom < 0;
            }
            """);
        isOffScreen.Should().BeTrue("a página de exemplo é mais alta que a tela, e o trecho fica no começo dela");
    }

    public Task<double> ScrollAsync() => Page.EvaluateAsync<double>("() => window.scrollY");

    public Task ScrollToTopAsync() => Page.EvaluateAsync("() => window.scrollTo(0, 0)");

    public Task ScrollToEndAsync() => Page.EvaluateAsync("() => window.scrollTo(0, document.documentElement.scrollHeight)");

    /// <summary>O que, à vista, dá para tocar e mede menos de 44×44 px, e quantos foram medidos.</summary>
    public Task<string[]> SmallTargetsAsync() => Page.EvaluateAsync<string[]>(
        """
        () => [...document.querySelectorAll('a[href], button, select, textarea, input:not([type=hidden])')]
          .filter(element => element.checkVisibility())
          .map(element => ({ element, box: element.getBoundingClientRect() }))
          .filter(({ box }) => box.width < 44 || box.height < 44)
          .map(({ element, box }) => `${element.localName} "${element.textContent.trim() || element.name}": ${box.width}×${box.height}`)
        """);

    /// <summary>Cada texto à vista com letra menor que 14 px.</summary>
    public Task<string[]> SmallTextsAsync() => Page.EvaluateAsync<string[]>(
        """
        () => {
          const small = [];
          const texts = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          while (texts.nextNode()) {
            const element = texts.currentNode.parentElement;
            const size = parseFloat(getComputedStyle(element).fontSize);
            if (texts.currentNode.data.trim() && element.checkVisibility() && size < 14) {
              small.push(`"${texts.currentNode.data.trim()}": ${size}px`);
            }
          }
          return small;
        }
        """);

    /// <summary>O tamanho de cada imagem e ícone no lugar da miniatura do <c>SongRow</c>, com o nome da marca.</summary>
    public Task<string[]> ThumbnailsAsync() => Page.EvaluateAsync<string[]>(
        """
        () => [...document.querySelectorAll('.song > img, .song > .icon')]
          .map(element => ({ name: element.localName, box: element.getBoundingClientRect() }))
          .map(({ name, box }) => `${name} ${box.width}×${box.height}`)
        """);

    /// <summary>Quais destes seletores não acham nada à vista.</summary>
    public Task<string[]> MissingAsync(string[] selectors) => Page.EvaluateAsync<string[]>(
        "selectors => selectors.filter(selector => ![...document.querySelectorAll(selector)].some(element => element.checkVisibility()))",
        selectors);

    /// <summary>Cada classe da página que, num elemento com o atributo <c>hidden</c>, ainda o deixa aparecer.</summary>
    public Task<string[]> ClassesThatIgnoreHiddenAsync() => Page.EvaluateAsync<string[]>(
        """
        () => {
          const visible = [...document.querySelectorAll('[class]')].filter(element => element.checkVisibility());
          const wrong = visible.filter(element => {
            element.setAttribute('hidden', '');
            const shows = getComputedStyle(element).display !== 'none';
            element.removeAttribute('hidden');
            return shows;
          });
          return [...new Set(wrong.map(element => element.getAttribute('class')))];
        }
        """);

    private Task<IAsyncDisposable> AnswerWithNothingAsync(string method) => Page.RouteAsync(
        IsPage,
        route => string.Equals(route.Request.Method, method, StringComparison.Ordinal)
            ? route.FulfillAsync(new() { Status = 204 })
            : route.ContinueAsync());

    private Task<IAsyncDisposable> RewriteAsync(Func<string, string> rewrite) => Page.RouteAsync(IsPage, async route =>
    {
        var response = await route.FetchAsync();
        var html = await response.TextAsync();
        await route.FulfillAsync(new()
        {
            Status = response.Status,
            ContentType = "text/html; charset=utf-8",
            Body = rewrite(html),
        });
    });

    private static bool IsPage(string url) => string.Equals(new Uri(url).AbsolutePath, Path, StringComparison.Ordinal);

    private static bool IsFragment(string url) => string.Equals(new Uri(url).AbsolutePath, FragmentPath, StringComparison.Ordinal);
}
