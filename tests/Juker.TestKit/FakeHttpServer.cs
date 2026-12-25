using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Extensions;
using WireMock.Server;
using WireMock.Settings;

namespace Juker.TestKit;

/// <summary>Servidor HTTP fake (WireMock.Net) que responde com as gravações de <c>Recordings/*.json</c> (ADR-0012, regra 8).</summary>
/// <remarks>
/// As gravações são mapeamentos estáticos do WireMock; o <c>README.md</c> da pasta diz a origem de cada uma.
/// Requisições sem gravação correspondente recebem 404 do WireMock (nunca chegam à API real).
/// </remarks>
public sealed class FakeHttpServer : IDisposable
{
    private const string RecordingsDirectory = "Recordings";

    private readonly WireMockServer _server;
    private readonly ConcurrentQueue<Uri> _requests = new();

    public FakeHttpServer()
    {
        _server = WireMockServer.Start(new WireMockServerSettings { PreWireMockMiddlewareInit = RecordRequests });

        var recordings = Path.Combine(AppContext.BaseDirectory, RecordingsDirectory);
        if (Directory.Exists(recordings))
        {
            _server.ReadStaticMappings(recordings);
        }
    }

    /// <summary>URL base do servidor fake, para apontar os clientes HTTP tipados.</summary>
    public Uri BaseUrl => new(_server.Url!, UriKind.Absolute);

    /// <summary>Os endereços pedidos, na ordem de chegada. Cada um entra antes de a resposta sair (SPEC-0016).</summary>
    public IReadOnlyList<Uri> Requests => [.. _requests];

    public void Dispose() => _server.Dispose();

    // O registro do próprio WireMock só ganha a chamada depois da resposta: não serve para a que demora.
    private void RecordRequests(object app) => ((IApplicationBuilder)app).Use((context, next) =>
    {
        _requests.Enqueue(new Uri(context.Request.GetEncodedUrl()));
        return next(context);
    });
}
