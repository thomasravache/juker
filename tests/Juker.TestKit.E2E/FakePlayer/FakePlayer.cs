using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Juker.TestKit.E2E;

/// <summary>
/// O player do YouTube de mentira, para a tela da TV nos E2E (SPEC-0021, seção 6). Entra no lugar do <c>iframe_api</c> de uma
/// página só, e nenhum pedido dela sai da máquina. O comportamento de cada vídeo vem do código dele (<see cref="VideoId"/>).
/// </summary>
/// <remarks>O que pode ser diferente do player de verdade está escrito em <see cref="FakePlayerScript"/>.</remarks>
public sealed partial class FakePlayer
{
    private const string ApiUrl = "https://www.youtube.com/iframe_api";
    private const string EmbedUrl = "https://www.youtube.com/embed/";
    private const string LoadedBinding = "fakePlayerLoaded";
    private const string UnlockedBinding = "fakePlayerUnlocked";
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";

    // O que fica dentro do iframe: nada além do que o axe pede de uma página.
    private const string EmbedPage =
        """
        <!doctype html>
        <html lang="pt-BR"><head><meta charset="utf-8"><title>Vídeo de teste</title></head><body><main></main></body></html>
        """;

    private readonly IPage _page;
    private readonly FakePlayerMode _mode;
    private readonly Lock _lock = new();

    // Fora da página, para sobreviver a uma recarga dela.
    private readonly List<string> _loads = [];
    private bool _unlocked;

    private FakePlayer(IPage page, FakePlayerMode mode)
    {
        _page = page;
        _mode = mode;
    }

    /// <summary>Troca o player nesta página e barra todo outro endereço de fora. Chame antes de abrir <c>/tv</c>.</summary>
    public static async Task<FakePlayer> InstallAsync(IPage page, FakePlayerMode mode = FakePlayerMode.Ready)
    {
        ArgumentNullException.ThrowIfNull(page);

        var player = new FakePlayer(page, mode);
        await page.ExposeFunctionAsync<string>(LoadedBinding, player.AddLoad);
        await page.ExposeFunctionAsync(UnlockedBinding, player.Unlock);
        await page.RouteAsync(OtherSite(), player.AnswerAsync);
        return player;
    }

    /// <summary>Um código de 11 letras, como <c>nor012-kfqz</c>: o modo, os segundos e 4 letras sorteadas.</summary>
    public static string VideoId(FakeVideo video = FakeVideo.Normal, int seconds = 180)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(seconds, 999);

        var kind = video switch
        {
            FakeVideo.Normal => "nor",
            FakeVideo.Refused => "blq",
            FakeVideo.Stalls => "trv",
            FakeVideo.RepeatsEnd => "rep",
            _ => throw new ArgumentOutOfRangeException(nameof(video), video, "Vídeo sem código."),
        };
        return string.Create(CultureInfo.InvariantCulture, $"{kind}{seconds:000}-{RandomNumberGenerator.GetString(Letters, 4)}");
    }

    /// <summary>Os vídeos que a página mandou carregar, na ordem, contando os de antes de uma recarga dela.</summary>
    public Task<IReadOnlyList<string>> GetLoadsAsync()
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<string>>([.. _loads]);
        }
    }

    /// <summary>O vídeo que toca acaba agora.</summary>
    public Task EndVideoAsync() => _page.EvaluateAsync("() => window.fakePlayer.end()");

    /// <summary>O vídeo carregado para e o player dá este erro.</summary>
    internal Task FailAsync(int code) => _page.EvaluateAsync("code => window.fakePlayer.fail(code)", code);

    /// <summary>O que ele faz agora, ou nulo se a página não o abriu.</summary>
    internal async Task<FakePlayerState?> GetStateAsync()
    {
        try
        {
            var json = await _page.EvaluateAsync<string>("() => JSON.stringify(window.fakePlayer?.state() ?? null)");
            return JsonSerializer.Deserialize<FakePlayerState>(json, JsonSerializerOptions.Web);
        }
        catch (PlaywrightException error) when (error.Message.Contains("Execution context was destroyed", StringComparison.Ordinal))
        {
            return null; // A página foi trocada no meio da pergunta, e a nova ainda não abriu o player.
        }
    }

    // Escrito também na sintaxe do JavaScript: quem o confere é o navegador.
    [GeneratedRegex(@"^https?:\/\/(?!(?:localhost|127\.0\.0\.1|\[::1\])(?:[:\/]|$))", RegexOptions.None, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex OtherSite();

    private void AddLoad(string videoId)
    {
        lock (_lock)
        {
            _loads.Add(videoId);
        }
    }

    private void Unlock()
    {
        lock (_lock)
        {
            _unlocked = true;
        }
    }

    private Task AnswerAsync(IRoute route)
    {
        var url = route.Request.Url;
        if (string.Equals(url, ApiUrl, StringComparison.Ordinal))
        {
            return route.FulfillAsync(new() { ContentType = "text/javascript; charset=utf-8", Body = Script() });
        }

        return url.StartsWith(EmbedUrl, StringComparison.Ordinal)
            ? route.FulfillAsync(new() { ContentType = "text/html; charset=utf-8", Body = EmbedPage })
            : route.AbortAsync("blockedbyclient");
    }

    private string Script()
    {
        lock (_lock)
        {
            var isBlocked = _mode == FakePlayerMode.SoundBlocked && !_unlocked;
            return FakePlayerScript.Create(_mode == FakePlayerMode.NeverOpens, isBlocked, _loads);
        }
    }
}
