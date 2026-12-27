using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Cli;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary><c>juker admin test-alert</c>: o que ele manda, o que mostra e com que saída acaba.</summary>
[Trait("Category", "Integration")]
public sealed class TestAlertCommandTests(PostgresFixture db)
{
    private const string Sent = "Aviso de teste enviado.";
    private const string Text = "Teste do Juker: os avisos chegam aqui.";

    [Theory]
    [InlineData("127.0.0.1", 1)]
    [InlineData("localhost", 1)]
    [InlineData("127.0.0.1", 2, 500)]
    [InlineData("127.0.0.1", 1, 204)]
    [Trait("Spec", "SPEC-0008:IT-02")]
    public async Task Aviso_entregue_na_primeira_ou_na_segunda_tentativa_sai_com_0(string address, int calls, params int[] answers)
    {
        await using var inbox = await AlertInbox.StartAsync();
        inbox.AnswerNext(answers);
        await using var host = new AlertsHost(db, new UriBuilder(inbox.Address) { Host = address }.Uri.AbsoluteUri);

        var result = await host.Factory.RunAdminAsync(["test-alert"]);

        result.Error.Should().BeEmpty();
        result.Output.Trim().Should().Be(Sent);
        result.ExitCode.Should().Be(0);
        inbox.Texts.Should().HaveCount(calls).And.AllBe(Text);
        ShouldNotShowTheAddress(inbox, host, result);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-02")]
    public async Task Destino_que_recusa_duas_vezes_sai_com_1_e_o_status()
    {
        await using var inbox = await AlertInbox.StartAsync();
        inbox.AnswerNext(404, 404);
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);

        var result = await host.Factory.RunAdminAsync(["test-alert"]);

        ShouldFail(result, "O aviso não chegou: o destino respondeu 404.");
        inbox.Texts.Should().Equal(Text, Text);
        ShouldNotShowTheAddress(inbox, host, result);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-02")]
    public async Task Redirecionamento_nao_e_seguido()
    {
        // Dado um destino que manda para outro
        await using var other = await AlertInbox.StartAsync();
        await using var inbox = await AlertInbox.StartAsync();
        inbox.RedirectTo = other.Address;
        inbox.AnswerNext(302, 302);
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);

        var result = await host.Factory.RunAdminAsync(["test-alert"]);

        ShouldFail(result, "O aviso não chegou: o destino respondeu 302.");
        inbox.Texts.Should().Equal(Text, Text);
        other.Calls.Should().BeEmpty();
        ShouldNotShowTheAddress(inbox, host, result);
        ShouldNotShowTheAddress(other, host, result);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-02")]
    public async Task Destino_que_nao_atende_sai_com_1()
    {
        using var closed = LocalPort.Closed();
        await using var host = new AlertsHost(db, $"http://127.0.0.1:{closed.Number}/avisos/{AlertInbox.SecretPart}");

        var result = await host.Factory.RunAdminAsync(["test-alert"]);

        ShouldFail(result, "O aviso não chegou: o destino não respondeu.");
        string.Join('\n', [.. host.Log.Lines, result.Output, result.Error])
            .Should().NotContainAny(AlertInbox.SecretPart, $"127.0.0.1:{closed.Number}");
    }

    [Theory]
    [InlineData("", "Falta o endereço dos avisos (Alerts:WebhookUrl).")]
    [InlineData("http://avisos.exemplo/x", "A configuração Alerts:WebhookUrl precisa ser um endereço https://.")]
    [InlineData("avisos.exemplo", "A configuração Alerts:WebhookUrl precisa ser um endereço https://.")]
    [Trait("Spec", "SPEC-0008:IT-02")]
    public async Task Sem_endereco_ou_com_endereco_invalido_diz_o_que_falta_sem_mostrar_o_valor(string address, string message)
    {
        await using var host = new AlertsHost(db, address);

        var result = await host.Factory.RunAdminAsync(["test-alert"]);

        ShouldFail(result, message);
        string.Join('\n', [.. host.Log.Lines, result.Output, result.Error]).Should().NotContain("avisos.exemplo");
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-02")]
    public async Task Endereco_nao_aparece_no_trace_do_envio()
    {
        // Dado alguém que ouve o trace de toda chamada HTTP
        await using var inbox = await AlertInbox.StartAsync();
        await using var host = new AlertsHost(db, inbox.Address.AbsoluteUri);
        using var telemetry = new HttpClientTelemetry(inbox.Address.Port);

        // Quando o aviso é entregue, então o endereço não está lá
        (await host.Factory.RunAdminAsync(["test-alert"])).ExitCode.Should().Be(0);
        inbox.Calls.Should().ContainSingle();
        inbox.ShouldNotAppearIn(string.Join('\n', telemetry.Activities));

        // E estaria, se o envio fosse por um cliente comum do mesmo host
        using var client = host.Factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient("comum");
        using var response = await client.GetAsync(inbox.Address, TestContext.Current.CancellationToken);
        telemetry.Activities.Should().ContainSingle().Which.Should().Contain(AlertInbox.SecretPart);
    }

    private static void ShouldFail(AdminResult result, string message)
    {
        result.Error.Trim().Should().Be(message);
        result.Output.Should().BeEmpty();
        result.ExitCode.Should().Be(1);
    }

    private static void ShouldNotShowTheAddress(AlertInbox inbox, AlertsHost host, AdminResult result) =>
        inbox.ShouldNotAppearIn(string.Join('\n', [.. host.Log.Lines, result.Output, result.Error]));
}
