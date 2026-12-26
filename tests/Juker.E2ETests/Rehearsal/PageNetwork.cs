using System.Collections.Concurrent;
using Juker.E2ETests.Tv;
using Microsoft.Playwright;

namespace Juker.E2ETests.Rehearsal;

/// <summary>A rede de uma página, que o teste corta e religa.</summary>
internal sealed class PageNetwork
{
    private const double LongestWait = 12;

    private readonly IPage _page;
    private readonly ConcurrentDictionary<IRequest, string> _onTheWay = new();

    /// <param name="page">A página, já aberta: as perguntas dela contam daqui em diante.</param>
    public PageNetwork(IPage page)
    {
        _page = page;
        page.Request += (_, request) => _onTheWay[request] = request.Url;
        page.RequestFinished += (_, request) => Forget(request);
        page.RequestFailed += (_, request) => Forget(request);
    }

    /// <summary>
    /// Corta a rede e espera acabar o que já estava a caminho: sem rede a página não pergunta mais, mas uma pergunta feita com o host
    /// parado fica presa no proxy do Aspire, que a entrega assim que ele sobe.
    /// </summary>
    public async Task CutAsync()
    {
        await _page.Context.SetOfflineAsync(true);
        await Waiting.UntilAsync(
            "a página desiste do que pediu",
            () => Task.FromResult(_onTheWay.IsEmpty),
            LongestWait,
            () => $"A caminho: {string.Join(", ", _onTheWay.Values)}");
    }

    public Task RestoreAsync() => _page.Context.SetOfflineAsync(false);

    private void Forget(IRequest request) => _onTheWay.TryRemove(request, out _);
}
