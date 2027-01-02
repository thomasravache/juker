using System.Collections.Concurrent;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Http;

namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>
/// O Healthchecks.io falso. Cada verificação tem um endereço com um código sorteado: chamado puro, é o sinal bom; com <c>/fail</c>, o de
/// falha. Guarda cada sinal, com tudo o que o serviço ficaria sabendo.
/// </summary>
/// <remarks>
/// Escrito a partir de "Pinging API" (https://healthchecks.io/docs/http_api/) e "Attaching Logs" (https://healthchecks.io/docs/attaching_logs/),
/// lidas em 2027-01-02: aceita HEAD, GET e POST, guarda só o corpo de um POST, e até 100 kB; endereço de outro jeito responde 400. Uma
/// verificação que não existe, ou que alguém apagou, responde 200 com "OK (not found)", no sinal bom e no de falha; só o <c>/log</c> dela
/// responde 404. Quem olha só o status acha que o sinal chegou.
/// </remarks>
[UnsupportedOSPlatform("windows")]
internal sealed class FakeSignals : IAsyncDisposable
{
    private const int MostBytes = 100_000;

    private static readonly string[] Kinds = ["", "start", "fail", "log"];

    private readonly ConcurrentQueue<SignalPing> _pings = new();
    private readonly ConcurrentQueue<SignalPing> _lost = new();
    private readonly ConcurrentDictionary<string, bool> _checks = new(StringComparer.Ordinal);
    private OutsideService _service = null!;

    private FakeSignals()
    {
    }

    /// <summary>O status das próximas respostas. Com outro que não 200, o sinal se perde, como com o serviço fora do ar.</summary>
    public int Status { get; set; } = StatusCodes.Status200OK;

    /// <summary>Os sinais de todas as verificações, na ordem de chegada.</summary>
    public IReadOnlyList<SignalPing> Pings => [.. _pings];

    /// <summary>Os sinais para verificações que não existem. O serviço não os guarda: só o teste sabe deles.</summary>
    public IReadOnlyList<SignalPing> Lost => [.. _lost];

    public static async Task<FakeSignals> StartAsync(CancellationToken cancellationToken)
    {
        var fake = new FakeSignals();
        fake._service = await OutsideService.StartAsync(fake.AnswerAsync, cancellationToken);
        return fake;
    }

    /// <summary>Cria uma verificação, antes de o primeiro sinal chegar. Devolve o código dela, que é segredo.</summary>
    public string NewCheck()
    {
        var check = Guid.NewGuid().ToString();
        _checks[check] = true;
        return check;
    }

    /// <summary>Alguém apaga a verificação no site. O endereço dela continua respondendo 200.</summary>
    public void DeleteCheck(string check) => _checks.TryRemove(check, out _);

    /// <summary>O endereço de uma verificação para quem roda nesta máquina.</summary>
    public string AddressOf(string check) => new Uri(_service.Here, check).AbsoluteUri;

    /// <summary>O mesmo, para quem roda num contêiner.</summary>
    public string AddressFromContainer(string check) => new Uri(_service.FromContainer, check).AbsoluteUri;

    /// <summary>Os sinais de uma verificação, na ordem de chegada.</summary>
    public IReadOnlyList<SignalPing> PingsOf(string check) => [.. _pings.Where(ping => string.Equals(ping.Check, check, StringComparison.Ordinal))];

    /// <summary>Esquece o que já chegou.</summary>
    public void Forget()
    {
        _pings.Clear();
        _lost.Clear();
    }

    public ValueTask DisposeAsync() => _service.DisposeAsync();

    private async Task AnswerAsync(HttpContext http)
    {
        var parts = http.Request.Path.Value!.Trim('/').Split('/');
        var kind = parts.Length == 2 ? parts[1] : "";
        var isRight = parts.Length is 1 or 2 && Guid.TryParseExact(parts[0], "D", out _)
            && (Kinds.Contains(kind, StringComparer.Ordinal) || byte.TryParse(kind, out _))
            && (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method) || HttpMethods.IsPost(http.Request.Method));
        if (!isRight)
        {
            _pings.Enqueue(new SignalPing("", $"endereço errado: {http.Request.Method} {http.Request.Path}", "", ""));
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            await http.Response.WriteAsync("invalid url format", http.RequestAborted);
            return;
        }

        using var reader = new StreamReader(http.Request.Body);
        var sent = await reader.ReadToEndAsync(http.RequestAborted);
        var body = HttpMethods.IsPost(http.Request.Method) ? sent[..Math.Min(sent.Length, MostBytes)] : "";
        var isKnown = _checks.ContainsKey(parts[0]);
        if (Status == StatusCodes.Status200OK)
        {
            var headers = string.Join('\n', http.Request.Headers.Select(header => $"{header.Key}: {header.Value}"));
            (isKnown ? _pings : _lost).Enqueue(new SignalPing(parts[0], kind, body, $"{http.Request.Method} {http.Request.Path}{http.Request.QueryString}\n{headers}\n{sent}"));
        }

        var isLog = string.Equals(kind, "log", StringComparison.Ordinal);
        http.Response.StatusCode = Status == StatusCodes.Status200OK && isLog && !isKnown ? StatusCodes.Status404NotFound : Status;
        http.Response.ContentType = "text/plain; charset=utf-8";
        await http.Response.WriteAsync(isKnown ? "OK" : isLog ? "not found" : "OK (not found)", http.RequestAborted);
    }
}
