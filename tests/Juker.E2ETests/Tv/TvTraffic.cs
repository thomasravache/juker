using System.Collections.Concurrent;
using System.Text.Json;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Tv;

/// <summary>O que a página da TV fala com o Juker, visto da rede; também a prende sem resposta quando o teste quer.</summary>
internal sealed class TvTraffic
{
    private const string SyncPath = "/api/v1/tv/sync";
    private const string SyncPattern = $"**{SyncPath}";

    private readonly IPage _page;
    private readonly ConcurrentQueue<SentBeat> _beats = new();
    private readonly ConcurrentQueue<int> _statuses = new();
    private readonly ConcurrentQueue<string> _problems = new();
    private readonly ConcurrentQueue<IRoute> _held = new();
    private readonly ConcurrentQueue<string> _outside = new();
    private int _pages;

    public TvTraffic(IPage page)
    {
        _page = page;
        page.Request += (_, request) =>
        {
            var url = new Uri(request.Url);
            if (url.Scheme.StartsWith("http", StringComparison.Ordinal) && !url.IsLoopback)
            {
                _outside.Enqueue(request.Url);
            }

            if (IsSync(request.Url))
            {
                _beats.Enqueue(JsonSerializer.Deserialize<SentBeat>(request.PostData!, JsonSerializerOptions.Web)!);
            }
        };
        page.Response += (_, response) =>
        {
            if (IsSync(response.Url))
            {
                _statuses.Enqueue(response.Status);
            }
        };
        page.DOMContentLoaded += (_, _) => Interlocked.Increment(ref _pages);
        page.PageError += (_, error) => _problems.Enqueue(error);
        page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.Ordinal))
            {
                _problems.Enqueue(message.Text);
            }
        };
    }

    /// <summary>As batidas mandadas, na ordem.</summary>
    public IReadOnlyList<SentBeat> Beats => [.. _beats];

    /// <summary>O status de cada resposta de batida.</summary>
    public IReadOnlyList<int> Statuses => [.. _statuses];

    /// <summary>Exceção da página e erro do console, como o de um pedido que a política de segurança barra.</summary>
    public IReadOnlyList<string> Problems => [.. _problems];

    /// <summary>Os endereços de fora do Juker que a página pediu.</summary>
    public IReadOnlyList<string> Outside => [.. _outside];

    /// <summary>Quantas batidas estão presas.</summary>
    public int Held => _held.Count;

    /// <summary>Quantas páginas foram abertas nesta aba, contando cada recarga.</summary>
    public int Pages => Volatile.Read(ref _pages);

    /// <summary>As batidas saem e nunca voltam: nem resposta, nem erro.</summary>
    public Task HoldAsync() => _page.RouteAsync(SyncPattern, _held.Enqueue);

    /// <summary>As próximas batidas chegam ao Juker. As presas acabam aqui, porque a página já desistiu delas.</summary>
    public async Task ReleaseAsync()
    {
        await _page.UnrouteAsync(SyncPattern);
        while (_held.TryDequeue(out var route))
        {
            try
            {
                await route.AbortAsync();
            }
            catch (PlaywrightException)
            {
                // a página já tinha desistido desta
            }
        }
    }

    /// <summary>Dali em diante, toda batida recebe esta resposta, sem chegar ao Juker; as presas também.</summary>
    public async Task AnswerAsync(TvAnswer answer)
    {
        var body = JsonSerializer.Serialize(answer, JsonSerializerOptions.Web);
        await _page.RouteAsync(SyncPattern, ReplyAsync);
        while (_held.TryDequeue(out var route))
        {
            await ReplyAsync(route);
        }

        Task ReplyAsync(IRoute route) => route.FulfillAsync(new() { ContentType = "application/json", Body = body });
    }

    private static bool IsSync(string url) => string.Equals(new Uri(url).AbsolutePath, SyncPath, StringComparison.Ordinal);
}
