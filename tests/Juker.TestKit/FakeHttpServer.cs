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
    private readonly SemaphoreSlim _released = new(0);
    private volatile bool _holding;

    public FakeHttpServer()
    {
        KeepConsole();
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

    /// <summary>Daqui em diante, cada resposta só sai com um <see cref="ReleaseAnswer"/>: o teste decide a demora (SPEC-0016).</summary>
    public void HoldAnswers() => _holding = true;

    /// <summary>Solta uma resposta: a que espera ou, se nenhuma espera, a próxima.</summary>
    public void ReleaseAnswer() => _released.Release();

    public void Dispose()
    {
        _server.Dispose();
        _released.Dispose();
    }

    // O WireMockServer sempre cria um WireMockConsoleLogger, mesmo com outro Logger na configuração, e ele atribui o
    // Console.OutputEncoding. No Unix, isso descarrega e joga fora o Console.Out e o Console.Error com a trava do Console
    // na mão, e pode parar para sempre junto com um host que escreve no log. Escritor definido por SetOut e SetError fica
    // de fora disso: aqui, cada um é definido como ele mesmo.
    private static void KeepConsole()
    {
#pragma warning disable RS0030 // Só o próprio Console impede a troca; nada é escrito nele
        Console.SetOut(Console.Out);
        Console.SetError(Console.Error);
#pragma warning restore RS0030
    }

    // O registro do próprio WireMock só ganha a chamada depois da resposta: não serve para a que demora.
    private void RecordRequests(object app) => ((IApplicationBuilder)app).Use(async (context, next) =>
    {
        _requests.Enqueue(new Uri(context.Request.GetEncodedUrl()));
        if (_holding)
        {
            await _released.WaitAsync(context.RequestAborted);
        }

        await next(context);
    });
}
