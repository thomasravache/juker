using System.Text.Json;
using Jint;
using Jint.Runtime.Modules;

namespace Juker.Web.UnitTests.Tv;

/// <summary>
/// O computador da TV de mentira, com o <c>main.js</c>, o <c>core.js</c>, o <c>api.js</c> e o <c>youtube.js</c> de verdade.
/// Quando a página abre <c>/tv</c> de novo, começa outra, sem lembrar nada, e a noite continua.
/// </summary>
internal sealed class TvBrowser : IDisposable
{
    private readonly TvBar _bar;
    private readonly Outside _outside;
    private Engine? _page;
    private double _openedAt;
    private double _now;

    public TvBrowser(TvBar bar)
    {
        _bar = bar;
        _outside = new Outside(this);
    }

    /// <summary>O script do YouTube não carrega.</summary>
    public bool IsYouTubeDown { get; set; }

    /// <summary>O <c>youtube.js</c> não chega do Juker.</summary>
    public bool IsPlayerFileMissing { get; set; }

    public bool IsSoundBlocked { get; set; }

    /// <summary>As ordens que o player recebeu, cada <c>/tv</c> aberto de novo e os erros do console, na ordem.</summary>
    public List<string> Moves { get; } = [];

    /// <summary>O que cada batida contou, de todas as páginas.</summary>
    public List<TvBody> Beats { get; } = [];

    /// <summary>O que a tela mostra agora.</summary>
    public TvView View => JsonSerializer.Deserialize<TvView>(_page!.Evaluate("JSON.stringify(page.view)").AsString(), JsonSerializerOptions.Web)!;

    public void PressEnter() => _page!.Execute("page.pressEnter()");

    /// <summary>Anda até este segundo da noite.</summary>
    public void PlayUntil(double seconds)
    {
        if (_page is null)
        {
            OpenPage();
        }

        while (true)
        {
            while (_page!.Evaluate($"runNext({JsonSerializer.Serialize((seconds - _openedAt) * 1000)})").AsBoolean())
            {
                // cada volta é um temporizador, com as promessas dele
            }

            _now = _openedAt + (_page.Evaluate("now").AsNumber() / 1000);
            if (!_page.Evaluate("page.isGone").AsBoolean())
            {
                return;
            }

            OpenPage();
        }
    }

    public void Dispose() => _page?.Dispose();

    private void OpenPage()
    {
        _openedAt = _now;
        _page?.Dispose();
        _page = new Engine(options => options.EnableModules(new Files(this)));
        _page.SetValue("outside", _outside);
        _page.Execute(TvBrowserScript.Page);
        _page.Modules.Import("./main.js");
    }

    /// <summary>O que a página alcança fora dela. Os nomes são os que o <see cref="TvBrowserScript"/> chama.</summary>
    private sealed class Outside(TvBrowser browser)
    {
        public bool IsSoundBlocked => browser.IsSoundBlocked;

        public bool IsRefused(string videoId) => browser._bar.Find(videoId).Error is not null;

        public void Note(string move) => browser.Moves.Add(move);

        public bool LoadYouTube(string address)
        {
            if (!string.Equals(address, "https://www.youtube.com/iframe_api", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"A página pediu o script {address}.");
            }

            return !browser.IsYouTubeDown;
        }

        public string? OpenTv() => browser._bar.Down ? null : "\"/tv\"";

        public string? Sync(string json, double at)
        {
            var body = JsonSerializer.Deserialize<TvBody>(json, JsonSerializerOptions.Web)!;
            browser.Beats.Add(body);
            var answer = browser._bar.Sync(body, browser._openedAt + at);
            return answer is null ? null : JsonSerializer.Serialize(answer, JsonSerializerOptions.Web);
        }
    }

    private sealed class Files(TvBrowser browser) : ModuleLoader
    {
        public override ResolvedSpecifier Resolve(string? referencingModuleLocation, ModuleRequest moduleRequest) =>
            new(moduleRequest, Path.GetFileName(moduleRequest.Specifier), Uri: null, SpecifierType.RelativeOrAbsolute);

        protected override string LoadModuleContents(Engine engine, ResolvedSpecifier resolved) => resolved.Key switch
        {
            "screen.js" => TvBrowserScript.Screen,
            "youtube.js" when browser.IsPlayerFileMissing => throw new IOException("O arquivo não chegou."),
            _ => TvScripts.Read($"tv/{resolved.Key}"),
        };
    }
}
