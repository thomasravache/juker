using System.Net;
using System.Net.Http.Json;

namespace Juker.TestKit.E2E;

/// <summary>
/// Cliente da API de controle de teste do host (<c>/_test/*</c>, só no ambiente E2E): monta pré-condições.
/// A jornada em teste é sempre feita pela interface (ADR-0013, regra 4).
/// </summary>
public sealed class TestControlClient
{
    private const string ClockAdvancePath = "/_test/clock/advance";
    private const string CommandPath = "/_test/cli";
    private const string TvPath = "/_test/tv";
    private const string RequestsPath = "/_test/requests";

    private readonly HttpClient _http;
    private readonly AdvancedTime _advanced;

    /// <param name="http">O cliente do host.</param>
    /// <param name="advanced">A soma do que a execução já adiantou, que é uma só. Sem ela, a soma é só a deste cliente.</param>
    internal TestControlClient(HttpClient http, AdvancedTime? advanced = null)
    {
        _http = http;
        _advanced = advanced ?? new AdvancedTime();
    }

    /// <summary>Avança o relógio do servidor (<c>POST /_test/clock/advance</c>).</summary>
    public async Task AdvanceClockAsync(TimeSpan by)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(by, TimeSpan.Zero);

        await PostAdvanceAsync(by);
        _advanced.Add(by);
    }

    /// <summary>Avança o relógio do servidor até a próxima vez em que forem essas horas em São Paulo.</summary>
    public async Task AdvanceClockToAsync(TimeOnly time)
    {
        // O relógio do host é o desta máquina mais o que já foi adiantado
        var seconds = NightClock.SecondsUntil(time, TimeProvider.System.GetUtcNow() + _advanced.Total);
        if (seconds > 0)
        {
            await AdvanceClockAsync(TimeSpan.FromSeconds(seconds));
        }
    }

    /// <summary>Roda um comando de administração dentro do servidor (<c>POST /_test/cli</c>); os argumentos vêm sem o <c>admin</c>.</summary>
    public async Task<AdminResult> RunAdminAsync(string[] args, string input = "")
    {
        ArgumentNullException.ThrowIfNull(args);

        using var response = await _http.PostAsJsonAsync(new Uri(CommandPath, UriKind.Relative), new { args, input });
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AdminResult>())!;
    }

    /// <summary>Conecta uma TV ao bar (<c>POST /_test/tv</c>); a anterior deixa de valer.</summary>
    public async Task<TestTv> ConnectTvAsync(string slug, CancellationToken cancellationToken) =>
        new(_http, (await PostAsync<TvConnection>(TvPath, new { slug }, cancellationToken)).Token);

    /// <summary>Pede a música com este título, por um aparelho novo da comanda (<c>POST /_test/requests</c>), e devolve o pedido.</summary>
    public async Task<Guid> AddRequestAsync(string slug, int comanda, string title, CancellationToken cancellationToken) =>
        (await PostAsync<AddedRequest>(RequestsPath, new { slug, comanda, title }, cancellationToken)).RequestId;

    /// <summary>Põe um host que acabou de subir na hora de teste: ele volta com o relógio da máquina.</summary>
    internal async Task RestoreClockAsync()
    {
        if (_advanced.Total > TimeSpan.Zero)
        {
            await PostAdvanceAsync(_advanced.Total);
        }
    }

    private async Task PostAdvanceAsync(TimeSpan by)
    {
        using var response = await _http.PostAsJsonAsync(new Uri(ClockAdvancePath, UriKind.Relative), new { seconds = by.TotalSeconds });
        await EnsureStatusAsync(response, HttpStatusCode.NoContent);
    }

    private async Task<T> PostAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(new Uri(path, UriKind.Relative), body, cancellationToken);
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<T>(cancellationToken))!;
    }

    private static async Task EnsureStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode == expected)
        {
            return;
        }

        var content = await response.Content.ReadAsStringAsync();
        throw new InvalidOperationException(
            $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri} respondeu {(int)response.StatusCode} " +
            $"(esperado {(int)expected}). O host está no ambiente E2E? Corpo: {content}");
    }

    private sealed record TvConnection(string Token);

    private sealed record AddedRequest(Guid RequestId);
}
