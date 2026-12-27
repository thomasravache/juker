using System.Text;
using AwesomeAssertions;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>
/// O navegador do celular de uma pessoa: guarda, devolve e apaga cookies como ele, cada um só no caminho dele, e deixa o teste
/// vê-los e trocá-los. Não segue redirecionamento.
/// </summary>
internal sealed class GuestPhone(HttpClient http, TimeProvider time) : IDisposable
{
    public const string SessionCookie = "__Host-juker-cliente";
    public const string DeviceCookie = "__Host-juker-aparelho";

    private const string Everywhere = "/";

    // O mesmo nome em dois caminhos são dois cookies.
    private readonly Dictionary<(string Name, string Path), string> _cookies = [];

    /// <summary>O código de sessão guardado, ou nulo.</summary>
    public string? Session => Cookie(SessionCookie);

    /// <summary>O código do aparelho guardado, que tem de existir.</summary>
    public Guid Device
    {
        get
        {
            Guid.TryParse(Cookie(DeviceCookie), out var device).Should().BeTrue("o aparelho recebeu um Guid. Veio: {0}", Cookie(DeviceCookie));
            return device;
        }
    }

    /// <summary>O valor do cookie que vai com os pedidos a este endereço, ou nulo.</summary>
    public string? Cookie(string name, string address = Everywhere) => _cookies
        .Where(cookie => string.Equals(cookie.Key.Name, name, StringComparison.Ordinal) && IsSentTo(address, cookie.Key.Path))
        .Select(cookie => cookie.Value)
        .FirstOrDefault();

    /// <summary>Troca o valor de um cookie; nulo o apaga.</summary>
    public void SetCookie(string name, string? value, string path = Everywhere)
    {
        _cookies.Remove((name, path));
        if (value is not null)
        {
            _cookies[(name, path)] = value;
        }
    }

    public Task<GuestPage> GetAsync(string path) => AskAsync(HttpMethod.Get, path, form: null);

    /// <summary>Envia um formulário com estes campos.</summary>
    public async Task<GuestPage> SendAsync(string path, params (string Name, object Value)[] fields)
    {
        using var form = new FormUrlEncodedContent(fields.Select(field => KeyValuePair.Create(field.Name, $"{field.Value}")));
        return await AskAsync(HttpMethod.Post, path, form);
    }

    /// <summary>Envia este corpo como está, com este <c>Content-Type</c> ou nenhum.</summary>
    public async Task<GuestPage> SendBodyAsync(string path, string? type, string body)
    {
        using var content = new ByteArrayContent(Encoding.ASCII.GetBytes(body));
        content.Headers.TryAddWithoutValidation(HeaderNames.ContentType, type);
        return await AskAsync(HttpMethod.Post, path, content);
    }

    public void Dispose() => http.Dispose();

    private async Task<GuestPage> AskAsync(HttpMethod method, string path, HttpContent? form)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = form };
        var cookies = _cookies.Where(cookie => IsSentTo(path.Split('?')[0], cookie.Key.Path)).Select(cookie => $"{cookie.Key.Name}={cookie.Value}").ToList();
        if (cookies.Count > 0)
        {
            request.Headers.Add(HeaderNames.Cookie, string.Join("; ", cookies));
        }

        using var response = await http.SendAsync(request, TestContext.Current.CancellationToken);
        var page = await GuestPage.ReadAsync(response);
        foreach (var cookie in page.Cookies)
        {
            var isOver = cookie.MaxAge <= TimeSpan.Zero || cookie.Expires <= time.GetUtcNow();
            SetCookie(cookie.Name.ToString(), isOver ? null : cookie.Value.ToString(), cookie.Path.HasValue ? cookie.Path.ToString() : Everywhere);
        }

        return page;
    }

    // A regra do navegador (RFC 6265, 5.1.4): "/b/rock" vale em "/b/rock/fila", e não em "/b/rock2" nem em "/b/ROCK".
    private static bool IsSentTo(string address, string path) =>
        address.StartsWith(path, StringComparison.Ordinal)
        && (address.Length == path.Length || path.EndsWith('/') || address[path.Length] == '/');
}
