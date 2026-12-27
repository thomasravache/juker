using System.Net.Http.Headers;
using System.Text.Json;
using Juker.Infrastructure.Telemetry;
using Microsoft.Extensions.Options;

namespace Juker.Host.Alerts;

/// <summary>O envio de uma mensagem ao endereço dos avisos, com o tempo limite e a nova tentativa (SPEC-0008, ADR-0018).</summary>
/// <remarks>O endereço é segredo: nada daqui, nem exceção, pode citá-lo.</remarks>
internal sealed class AlertSender(IHttpClientFactory clients, IOptions<AlertOptions> options, TimeProvider time)
{
    /// <summary>O nome do cliente HTTP, registrado sem redirecionamento, sem log e sem telemetria.</summary>
    public const string ClientName = "alerts";

    private const string NoAnswer = "o destino não respondeu.";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly MediaTypeHeaderValue Json = new("application/json");

    public AlertAddress Address { get; } = AlertAddress.Read(options.Value.WebhookUrl);

    /// <summary>Manda o texto, com uma nova tentativa na hora, e devolve nulo ou por que ele não chegou.</summary>
    public async Task<string?> SendAsync(string text, CancellationToken cancellationToken)
    {
        var address = Address.Value ?? throw new InvalidOperationException("Não há endereço para os avisos.");
        return await TryAsync(address, text, cancellationToken).ConfigureAwait(false) is null
            ? null
            : await TryAsync(address, text, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> TryAsync(Uri address, string text, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(Timeout, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            using var client = clients.CreateClient(ClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, address)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { text }), Json),
            };

            // Só o status interessa: o corpo da resposta, que pode não ter fim, nem é lido.
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, either.Token).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? null : $"o destino respondeu {(int)response.StatusCode}.";
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // A exceção não vai para o log: a mensagem dela traz o servidor e a porta do endereço.
            return NoAnswer;
        }
    }
}
