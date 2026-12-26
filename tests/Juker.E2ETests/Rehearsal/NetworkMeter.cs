using System.Collections.Concurrent;
using System.Text.Json;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Rehearsal;

/// <summary>O que uma página recebe pela rede, em bytes de verdade: comprimidos e com os cabeçalhos (CDP, só no Chromium).</summary>
internal sealed class NetworkMeter
{
    private readonly ConcurrentDictionary<string, string> _open = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<ReceivedFile> _files = new();
    private readonly ConcurrentQueue<string> _failures = new();

    private NetworkMeter()
    {
    }

    /// <summary>Os arquivos que já chegaram inteiros, na ordem.</summary>
    public IReadOnlyList<ReceivedFile> Files => [.. _files];

    /// <summary>Começa a medir. Chame antes de abrir a página.</summary>
    public static async Task<NetworkMeter> StartAsync(IPage page)
    {
        var meter = new NetworkMeter();
        var cdp = await page.Context.NewCDPSessionAsync(page);
        cdp.Event("Network.requestWillBeSent").OnEvent += (_, message) =>
            meter._open[IdOf(message)] = message!.Value.GetProperty("request").GetProperty("url").GetString()!;
        cdp.Event("Network.loadingFinished").OnEvent += (_, message) =>
        {
            // Guarda antes de tirar da espera: quem vê a espera vazia já encontra o arquivo
            if (meter._open.TryGetValue(IdOf(message), out var url))
            {
                meter._files.Enqueue(new ReceivedFile(url, (long)message!.Value.GetProperty("encodedDataLength").GetDouble()));
                meter._open.TryRemove(IdOf(message), out string? _);
            }
        };
        cdp.Event("Network.loadingFailed").OnEvent += (_, message) =>
        {
            if (meter._open.TryGetValue(IdOf(message), out var url))
            {
                meter._failures.Enqueue(url);
                meter._open.TryRemove(IdOf(message), out string? _);
            }
        };
        await cdp.SendAsync("Network.enable");
        return meter;
    }

    /// <summary>Espera tudo o que a página pediu chegar.</summary>
    public Task UntilQuietAsync() => Waiting.UntilAsync(
        "a página recebe tudo o que pediu",
        () => Task.FromResult(_open.IsEmpty && _failures.IsEmpty),
        describe: () => $"Faltam: {string.Join(", ", _open.Values)}. Falharam: {string.Join(", ", _failures)}");

    private static string IdOf(JsonElement? message) => message!.Value.GetProperty("requestId").GetString()!;
}
