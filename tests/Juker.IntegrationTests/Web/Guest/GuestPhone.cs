using System.Text;
using AwesomeAssertions;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>
/// O navegador do celular de uma pessoa: guarda, devolve e apaga cookies como ele, e deixa o teste vê-los e trocá-los. Não
/// segue redirecionamento.
/// </summary>
internal sealed class GuestPhone(HttpClient http, TimeProvider time) : IDisposable
{
    public const string SessionCookie = "__Host-juker-cliente";
    public const string DeviceCookie = "__Host-juker-aparelho";

    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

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

    public string? Cookie(string name) => _cookies.GetValueOrDefault(name);

    /// <summary>Troca o valor de um cookie; nulo o apaga.</summary>
    public void SetCookie(string name, string? value)
    {
        _cookies.Remove(name);
        if (value is not null)
        {
            _cookies[name] = value;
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
        if (_cookies.Count > 0)
        {
            request.Headers.Add(HeaderNames.Cookie, string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
        }

        using var response = await http.SendAsync(request, TestContext.Current.CancellationToken);
        var page = await GuestPage.ReadAsync(response);
        foreach (var cookie in page.Cookies)
        {
            var isOver = cookie.MaxAge <= TimeSpan.Zero || cookie.Expires <= time.GetUtcNow();
            SetCookie(cookie.Name.ToString(), isOver ? null : cookie.Value.ToString());
        }

        return page;
    }
}
