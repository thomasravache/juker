using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O navegador de uma pessoa no painel, com o cookie que o teste puser nele.</summary>
internal sealed class PanelClient(HttpClient http) : IDisposable
{
    /// <summary>O cliente HTTP por baixo, para o cookie e para as respostas cruas.</summary>
    public HttpClient Http { get; } = http;

    public Task<PanelPage> OpenAsync() => GetAsync("/admin");

    public async Task<PanelPage> GetAsync(string path)
    {
        using var response = await Http.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        return await PanelPage.ReadAsync(response);
    }

    /// <summary>Envia um formulário com estes campos.</summary>
    public async Task<PanelPage> SendAsync(string path, params (string Name, object Value)[] fields)
    {
        using var response = await PostAsync(path, fields);
        return await PanelPage.ReadAsync(response);
    }

    public async Task<HttpResponseMessage> PostAsync(string path, params (string Name, object Value)[] fields)
    {
        using var form = new FormUrlEncodedContent(fields.Select(field => KeyValuePair.Create(field.Name, $"{field.Value}")));
        return await Http.PostAsync(new Uri(path, UriKind.Relative), form, TestContext.Current.CancellationToken);
    }

    public void Dispose() => Http.Dispose();
}
