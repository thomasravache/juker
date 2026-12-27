using Xunit;

namespace Juker.TestKit.E2E;

/// <summary>
/// Sobe o <c>Juker.AppHost</c> (host e Postgres em container) com <c>ASPNETCORE_ENVIRONMENT=E2E</c>, uma vez por
/// execução (SPEC-0025, ADR-0013 regra 1). Com <c>JUKER_E2E_BASE_URL</c> definido, não sobe o AppHost: os testes
/// <c>Smoke</c> rodam contra a URL informada, sem a API <c>/_test/*</c>.
/// </summary>
/// <remarks>
/// Todas as instâncias do processo compartilham o mesmo AppHost: a primeira o sobe, com o relógio do servidor às 20:00
/// de São Paulo, e o <see cref="AppHostShutdown"/> do assembly de teste o desliga no fim da execução (SPEC-0031).
/// Cada teste cria os próprios dados (bar com slug único), então o compartilhamento não acopla testes.
/// </remarks>
public sealed class AspireAppFixture : IAsyncLifetime
{
    /// <summary>Variável com o endereço de um ambiente implantado (smoke de staging e produção).</summary>
    internal const string BaseUrlVariable = "JUKER_E2E_BASE_URL";

    private SharedAppHost? _app;
    private Uri? _hostUrl;
    private TestControlClient? _control;
    private HttpClient? _http;

    /// <summary>Endereço base do host (o do AppHost, ou <c>JUKER_E2E_BASE_URL</c> no smoke).</summary>
    public Uri HostUrl => _hostUrl ?? throw NotInitialized();

    /// <summary>Cliente da API de controle de teste do host (<c>/_test/*</c>, só no ambiente E2E).</summary>
    public TestControlClient Control
    {
        get
        {
            if (_hostUrl is null)
            {
                throw NotInitialized();
            }

            return _control ?? throw new InvalidOperationException(
                $"A API de teste /_test/* não existe com {BaseUrlVariable} definido (ambiente implantado): só os testes Smoke rodam contra a URL.");
        }
    }

    /// <summary>
    /// Se a cota do dia acabou no YouTube falso: tudo responde 403 <c>quotaExceeded</c> (SPEC-0038). Ele é um só para a execução:
    /// quem liga tem de desligar, também quando o teste falha.
    /// </summary>
    public bool IsVideoQuotaOver
    {
        get => App.IsVideoQuotaOver;
        set => App.IsVideoQuotaOver = value;
    }

    private SharedAppHost App => _app ?? throw (_hostUrl is null
        ? NotInitialized()
        : new InvalidOperationException($"Com {BaseUrlVariable} definido não há AppHost: o host da URL não é deste teste para parar nem subir."));

    public async ValueTask InitializeAsync()
    {
        var baseUrl = Environment.GetEnvironmentVariable(BaseUrlVariable);
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            _hostUrl = new Uri(baseUrl, UriKind.Absolute);
            return;
        }

        _app = await SharedAppHost.Run.GetAsync(TestContext.Current.CancellationToken);
        _hostUrl = _app.HostUrl;
        _http = _app.CreateHostClient();
        _control = _app.CreateControl(_http);
    }

    public ValueTask DisposeAsync()
    {
        _http?.Dispose();
        _http = null;
        _control = null;
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Para o <c>juker-host</c>, como uma queda, e volta quando ele não responde mais; o Postgres continua no ar. As outras classes usam o
    /// mesmo host: quem o para tem de subi-lo de novo.
    /// </summary>
    public Task StopHostAsync() => App.StopHostAsync();

    /// <summary>
    /// Sobe o host no mesmo endereço, espera <c>/health/ready</c> e põe o relógio dele de volta na hora de teste. Até esta chamada acabar,
    /// deixe as páginas sem rede: uma batida chegaria com a hora errada.
    /// </summary>
    public Task StartHostAsync() => App.StartHostAsync();

    private static InvalidOperationException NotInitialized() =>
        new($"{nameof(AspireAppFixture)} ainda não foi inicializado (InitializeAsync).");
}
