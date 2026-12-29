using System.Text.Json;
using System.Text.RegularExpressions;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Tv;

/// <summary>A tela conectada, em <c>/tv</c> (SPEC-0021). Procura tudo pelo texto: a estrutura é de quem a escreve.</summary>
internal sealed partial class TvScreen(IPage page) : PageObject(page)
{
    public const string Credit = "Vídeos do YouTube";
    public const string NowPlaying = "Tocando agora";
    public const string HouseSong = "Playlist da casa";
    public const string UpNext = "A seguir";
    public const string Invite = "Peça sua música";
    public const string Closed = "Pedidos pausados";
    public const string Empty = "A fila está vazia";
    public const string EmptyInvite = "Aponte a câmera e peça a primeira música";
    public const string AskStaff = "Peça o código à equipe do bar";
    public const string NotReady = "O YouTube não abriu. Tentando de novo…";
    public const string SoundBlocked = "Aperte Enter para ligar o som";
    public const string Offline = "Sem conexão com o Juker. Tentando de novo…";
    public const string Paused = "Pausado pelo bar";
    public const string OtherWindow = "O Juker está aberto em outra janela.";

    /// <summary>Todo texto da seção 6 que a tela mostra ou esconde inteiro.</summary>
    private static readonly string[] FixedTexts =
    [
        Credit, NowPlaying, "Clipe", "Karaokê", "Letra", "Ao vivo", HouseSong, UpNext, Invite, Closed, Empty, EmptyInvite, AskStaff,
        NotReady, SoundBlocked, Offline, Paused, OtherWindow,
    ];

    // O texto que se vê, com o tamanho da letra. O que está dentro do iframe não é da tela.
    private const string ReadTexts =
        """
        () => {
          const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          const texts = [];
          while (walker.nextNode()) {
            const node = walker.currentNode;
            const element = node.parentElement;
            const range = document.createRange();
            range.selectNodeContents(node);
            const box = range.getBoundingClientRect();
            if (!node.data.trim() || element.closest('script, style, template') || box.width === 0 || box.height === 0
              || !element.checkVisibility({ opacityProperty: true, visibilityProperty: true })) {
              continue;
            }
            const outer = element.getBoundingClientRect();
            texts.push({
              text: node.data.trim(),
              fontSize: parseFloat(getComputedStyle(element).fontSize),
              isInside: outer.left >= -1 && outer.top >= -1 && outer.right <= innerWidth + 1 && outer.bottom <= innerHeight + 1,
            });
          }
          return JSON.stringify(texts);
        }
        """;

    private const string ReadSeen =
        """
        () => [...document.body.querySelectorAll('*')]
          .filter(element => !element.closest('script, style, template')
            && element.checkVisibility({ opacityProperty: true, visibilityProperty: true })
            && element.getBoundingClientRect().height > 0)
          .flatMap(element => [
            element.innerText ?? '',
            ...[...element.childNodes].filter(node => node.nodeType === Node.TEXT_NODE).map(node => node.data),
          ])
        """;

    public ILocator Video => Page.Locator("iframe");

    /// <summary>As músicas de "A seguir" que estão à vista, na ordem.</summary>
    public ILocator Next => Page.Locator("section")
        .Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = UpNext, Exact = true }) })
        .GetByRole(AriaRole.Listitem);

    public ILocator QrCode => Page.Locator("img[src*='/api/v1/tv/qr.svg']").Filter(new() { Visible = true });

    public ILocator SoundButton => Page.GetByRole(AriaRole.Button, new() { Name = SoundBlocked, Exact = true });

    /// <summary>Os desenhos à vista nesta parte da tela.</summary>
    public static ILocator IconsIn(ILocator part) => part.Locator("svg").Filter(new() { Visible = true });

    /// <summary>
    /// Se este elemento aparece inteiro: nada em volta o corta, e ele cabe na tela. Do que só tem texto, contam as letras, também
    /// as que as reticências esconderiam.
    /// </summary>
    public static Task<bool> IsWholeAsync(ILocator one) => one.EvaluateAsync<bool>(
        """
        element => {
          const isText = element.childElementCount === 0 && element.textContent.trim() !== '';
          const range = document.createRange();
          range.selectNodeContents(element);
          const box = (isText ? range : element).getBoundingClientRect();
          const fits = limits => box.left >= limits.left - 1 && box.top >= limits.top - 1
            && box.right <= limits.right + 1 && box.bottom <= limits.bottom + 1;
          for (let around = isText ? element : element.parentElement; around !== null; around = around.parentElement) {
            if (getComputedStyle(around).overflow !== 'visible' && !fits(around.getBoundingClientRect())) {
              return false;
            }
          }
          return box.width > 0 && fits({ left: 0, top: 0, right: innerWidth, bottom: innerHeight });
        }
        """);

    /// <summary>O elemento à vista com este texto inteiro.</summary>
    public ILocator Text(string text) => Page.GetByText(text, new() { Exact = true }).Filter(new() { Visible = true });

    /// <summary>Os textos fixos da seção 6 que estão à vista agora, na ordem dela.</summary>
    public async Task<IReadOnlyList<string>> FixedTextsAsync()
    {
        var seen = await SeenAsync();
        return [.. FixedTexts.Where(seen.Contains)];
    }

    /// <summary>Se este texto está à vista, inteiro e sozinho, mesmo escrito em pedaços: "Pedido da comanda" e "12".</summary>
    public async Task<bool> ShowsAsync(string text) => (await SeenAsync()).Contains(text);

    /// <summary>Tudo o que se lê na tela: cada pedaço de texto e cada elemento inteiro, só com o que está à vista.</summary>
    public async Task<IReadOnlySet<string>> SeenAsync()
    {
        var texts = await Page.EvaluateAsync<string[]>(ReadSeen);
        return texts.Select(text => Spaces().Replace(text, " ").Trim()).Where(text => text.Length > 0).ToHashSet(StringComparer.Ordinal);
    }

    public async Task<IReadOnlyList<ScreenText>> ReadTextsAsync() =>
        JsonSerializer.Deserialize<ScreenText[]>(await Page.EvaluateAsync<string>(ReadTexts), JsonSerializerOptions.Web)!;

    public async Task<ScreenTitle> ReadTitleAsync(string title) => JsonSerializer.Deserialize<ScreenTitle>(
        await Text(title).EvaluateAsync<string>(
            """
            element => {
              const style = getComputedStyle(element);
              const fontSize = parseFloat(style.fontSize);
              const line = parseFloat(style.lineHeight) || fontSize * 1.2;
              return JSON.stringify({
                fontSize,
                lines: element.clientHeight / line,
                isCut: element.scrollHeight > element.clientHeight + 1 || element.scrollWidth > element.clientWidth + 1,
                hasEllipsis: style.webkitLineClamp !== 'none' || style.textOverflow === 'ellipsis',
              });
            }
            """),
        JsonSerializerOptions.Web)!;

    public async Task<VideoArea> ReadVideoAsync() => JsonSerializer.Deserialize<VideoArea>(
        await Video.EvaluateAsync<string>(
            """
            video => {
              const box = video.getBoundingClientRect();
              const covers = new Set();
              const steps = 40;
              for (let x = 0; x <= steps; x++) {
                for (let y = 0; y <= steps; y++) {
                  const found = document.elementFromPoint(
                    box.left + 1 + (box.width - 2) * x / steps, box.top + 1 + (box.height - 2) * y / steps);
                  if (found !== video) {
                    covers.add(found?.outerHTML.slice(0, 80) ?? 'fora da tela');
                  }
                }
              }
              return JSON.stringify({
                widthShare: box.width / innerWidth,
                isInside: box.left >= 0 && box.top >= 0 && box.right <= innerWidth && box.bottom <= innerHeight,
                coveredBy: [...covers],
              });
            }
            """),
        JsonSerializerOptions.Web)!;

    /// <summary>Os parâmetros com que o player foi aberto.</summary>
    public async Task<IReadOnlyDictionary<string, string>> PlayerOptionsAsync()
    {
        var pairs = await Video.EvaluateAsync<string[][]>("video => [...new URL(video.src).searchParams]");
        return pairs.ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Spaces();
}
