using System.Net;
using System.Security.Cryptography;
using System.Text;
using Juker.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>As chamadas à API do YouTube, com a chave, o tempo limite e a nova tentativa (SPEC-0016, ADR-0018).</summary>
/// <remarks>A chave vai no endereço: nenhum texto daqui, de log ou de erro, pode citar o endereço da chamada.</remarks>
internal sealed class YouTubeClient(
    HttpClient http, IOptions<YouTubeOptions> options, TimeProvider time, ILogger<YouTubeClient> logger)
{
    private const int MaxRetryDelayMilliseconds = 500;

    /// <summary>Quanto se espera por uma chamada, com a nova tentativa dentro.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly Action<ILogger, string, double, string, string, Exception?> LogCall =
        LoggerMessage.Define<string, double, string, string>(
            LogLevel.Information,
            new EventId(1, nameof(LogCall)),
            "Chamada ao YouTube: {Operation} em {ElapsedMilliseconds:0} ms, {Status}, resultado {Outcome}");

    /// <summary>Se há chave. Sem ela, nenhuma chamada pode sair.</summary>
    public bool HasKey => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    /// <summary>O corpo da resposta boa, ou o erro que a pessoa lê.</summary>
    /// <param name="operation">O recurso da API, como <c>videos</c>.</param>
    /// <param name="parameters">Os parâmetros, sem codificação e sem a chave.</param>
    public async Task<Result<string>> GetAsync(
        string operation, IEnumerable<(string Name, string Value)> parameters, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(Timeout, time);
        return await GetAsync(operation, parameters, static () => Task.FromResult(true), timeout.Token, ct).ConfigureAwait(false);
    }

    /// <summary>A chamada que divide o tempo com outras e pergunta antes de tentar de novo.</summary>
    /// <param name="operation">O recurso da API, como <c>search</c>.</param>
    /// <param name="parameters">Os parâmetros, sem codificação e sem a chave.</param>
    /// <param name="mayRetry">Se a nova tentativa pode sair. Falso devolve a falha da primeira.</param>
    /// <param name="timeout">O fim do tempo: a chamada que o passa fica sem resposta.</param>
    public async Task<Result<string>> GetAsync(
        string operation,
        IEnumerable<(string Name, string Value)> parameters,
        Func<Task<bool>> mayRetry,
        CancellationToken timeout,
        CancellationToken ct)
    {
        var query = string.Join(
            '&',
            parameters.Append((Name: "key", Value: options.Value.ApiKey!)).Select(pair => $"{pair.Name}={Uri.EscapeDataString(pair.Value)}"));
        var started = time.GetTimestamp();

        var answer = await AskAsync(new Uri(options.Value.BaseUrl!, $"{operation}?{query}"), mayRetry, timeout, ct).ConfigureAwait(false);

        var error = ErrorOf(answer);
        var status = answer.Status is { } code ? $"HTTP {(int)code}" : "sem resposta";
        LogCall(logger, operation, time.GetElapsedTime(started).TotalMilliseconds, status, error?.Code ?? "OK", null);
        return error is null ? Result<string>.Success(answer.Body) : Result<string>.Failure(error);
    }

    private static Error? ErrorOf(Answer answer) => answer.Status switch
    {
        HttpStatusCode.OK => null,
        HttpStatusCode.NotFound => YouTubeErrors.ListNotFound,
        HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized => YouTubeErrors.KeyRefused,
        HttpStatusCode.Forbidden => ReasonOf(answer.Body) switch
        {
            "quotaExceeded" or "dailyLimitExceeded" => YouTubeErrors.QuotaExceeded,
            "playlistItemsNotAccessible" => YouTubeErrors.ListNotFound,
            "rateLimitExceeded" => YouTubeErrors.NoAnswer,
            _ => YouTubeErrors.KeyRefused,
        },
        _ => YouTubeErrors.NoAnswer,
    };

    private static string? ReasonOf(string body) =>
        YouTubeJson.Read<Refusal>(body)?.Error?.Errors is [{ } first, ..] ? first.Reason : null;

    private async Task<Answer> AskAsync(Uri address, Func<Task<bool>> mayRetry, CancellationToken timeout, CancellationToken ct)
    {
        using var either = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout);
        try
        {
            var answer = await TryAsync(address, either.Token).ConfigureAwait(false);
            if (!answer.CanRetry)
            {
                return answer;
            }

            // No relógio do sistema: com o relógio parado dos testes, a espera não acabaria.
            var delay = TimeSpan.FromMilliseconds(RandomNumberGenerator.GetInt32(MaxRetryDelayMilliseconds + 1));
            await Task.Delay(delay, TimeProvider.System, either.Token).ConfigureAwait(false);
            return await mayRetry().ConfigureAwait(false) ? await TryAsync(address, either.Token).ConfigureAwait(false) : answer;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Answer.None;
        }
    }

    private async Task<Answer> TryAsync(Uri address, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(address, ct).ConfigureAwait(false);

            // Sempre UTF-8, que é a codificação do JSON: um charset inventado no cabeçalho faria o ReadAsStringAsync lançar.
            var body = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            return new Answer(response.StatusCode, Encoding.UTF8.GetString(body));
        }
        catch (HttpRequestException)
        {
            return Answer.None;
        }
    }

    /// <summary>O que voltou de uma tentativa.</summary>
    /// <param name="Status">Nulo quando não houve resposta.</param>
    private sealed record Answer(HttpStatusCode? Status, string Body)
    {
        public static readonly Answer None = new(null, "");

        public bool CanRetry => Status is null or >= HttpStatusCode.InternalServerError;
    }

    private sealed record Refusal(RefusalError? Error);

    private sealed record RefusalError(IReadOnlyList<RefusalReason?>? Errors);

    private sealed record RefusalReason(string? Reason);
}
