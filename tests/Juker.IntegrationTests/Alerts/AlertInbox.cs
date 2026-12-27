using System.Collections.Concurrent;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary>
/// O destino dos avisos: um servidor HTTP desta máquina, que guarda cada chamada e responde 200, o que o teste mandar ou nada.
/// </summary>
internal sealed class AlertInbox : IAsyncDisposable
{
    /// <summary>A parte do endereço que não pode aparecer em lugar nenhum. É inventada.</summary>
    public const string SecretPart = "canal-inventado-4471";

    private readonly WebApplication _app;
    private readonly ConcurrentQueue<AlertCall> _calls = new();
    private readonly ConcurrentQueue<int> _answers = new();
    private readonly TaskCompletionSource _closing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _isHolding;

    private AlertInbox()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        _app = builder.Build();
        _app.Run(AnswerAsync);
    }

    /// <summary>O endereço que o Juker recebe na configuração.</summary>
    public Uri Address { get; private set; } = null!;

    /// <summary>Se o destino recebe a chamada e não responde.</summary>
    public bool IsHolding
    {
        get => _isHolding;
        set => _isHolding = value;
    }

    /// <summary>Para onde vai quem recebe 302.</summary>
    public Uri? RedirectTo { get; set; }

    public IReadOnlyList<AlertCall> Calls => [.. _calls];

    /// <summary>O texto de cada chamada, que não pode ter mais nada no corpo.</summary>
    public IReadOnlyList<string> Texts => [.. _calls.Select(call => ReadText(call.Body))];

    public static async Task<AlertInbox> StartAsync()
    {
        var inbox = new AlertInbox();
        await inbox._app.StartAsync(TestContext.Current.CancellationToken);
        var address = inbox._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        inbox.Address = new Uri(new Uri(address), $"/avisos/{SecretPart}");
        return inbox;
    }

    /// <summary>Os status das próximas respostas, uma por chamada; depois delas, volta a responder 200.</summary>
    public void AnswerNext(params int[] statuses)
    {
        foreach (var status in statuses)
        {
            _answers.Enqueue(status);
        }
    }

    /// <summary>Espera o destino ter recebido esta quantidade de chamadas.</summary>
    public Task ReceivedAsync(int count) => Eventually.UntilAsync(
        $"{count} chamadas no destino dos avisos",
        () => Task.FromResult(_calls.Count >= count),
        TimeSpan.FromSeconds(30),
        TestContext.Current.CancellationToken);

    /// <summary>Nada do endereço está neste texto.</summary>
    public void ShouldNotAppearIn(string text) =>
        text.Should().NotContainAny(SecretPart, Address.Authority);

    public async ValueTask DisposeAsync()
    {
        _closing.TrySetResult();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private static string ReadText(string body)
    {
        using var json = JsonDocument.Parse(body);
        json.RootElement.EnumerateObject().Select(field => field.Name).Should().Equal(["text"], "o aviso só leva o texto");
        return json.RootElement.GetProperty("text").GetString()!;
    }

    private async Task AnswerAsync(HttpContext http)
    {
        using var reader = new StreamReader(http.Request.Body);
        var body = await reader.ReadToEndAsync(http.RequestAborted);
        var isHolding = IsHolding;
        _calls.Enqueue(new AlertCall(http.Request.Method, http.Request.Path, http.Request.ContentType, body));
        if (isHolding)
        {
            try
            {
                await _closing.Task.WaitAsync(http.RequestAborted);
            }
            catch (OperationCanceledException)
            {
                // quem chamou desistiu
            }

            return;
        }

        http.Response.StatusCode = _answers.TryDequeue(out var status) ? status : StatusCodes.Status200OK;
        if (http.Response.StatusCode == StatusCodes.Status302Found)
        {
            http.Response.Headers.Location = RedirectTo?.AbsoluteUri;
        }
    }
}
