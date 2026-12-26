using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Sessions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Um POST que nenhuma tela do Juker manda, antes e depois de entrar: a culpa é de quem mandou, e o log não acusa defeito.</summary>
[Trait("Category", "Integration")]
public sealed class MalformedFormTests(PostgresFixture db)
{
    private const string UrlEncoded = "application/x-www-form-urlencoded";

    private static readonly Dictionary<string, (string Type, string Body)> Broken = new(StringComparer.Ordinal)
    {
        ["campos demais"] = (UrlEncoded, string.Join('&', Enumerable.Range(0, 2_000).Select(number => $"a{number}=1"))),
        ["chave de 5000 letras"] = (UrlEncoded, $"{new string('a', 5_000)}=1"),
        ["multipart cortado"] = ("multipart/form-data; boundary=x", "--x\r\nContent-Disposition: form-data; name=\"comanda\"\r\n\r\n12"),
        ["multipart sem boundary"] = ("multipart/form-data", "abc"),
        ["caractere nulo"] = (UrlEncoded, "comanda=%00"), // Quem recusa é o leitor do ASP.NET: a tela nem vê a comanda.
    };

    public static TheoryData<string> BrokenNames => [.. Broken.Keys];

    [Theory]
    [MemberData(nameof(BrokenNames))]
    [Trait("Spec", "SPEC-0024:IT-02")]
    public async Task Formulario_que_nao_da_para_ler_e_400_sem_erro_no_log(string name)
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.ConfigureServices(services => services.RecordEverything(logs)));
        using var phone = await site.EnterAsync(12);
        var (type, body) = Broken[name];

        foreach (var address in new[] { "/b/rock", "/b/rock/pedidos" })
        {
            var page = await phone.SendBodyAsync(address, type, body);

            page.Status.Should().Be(HttpStatusCode.BadRequest, "é a resposta de {0}", address);
            page.Text.Should().Contain("Algo deu errado. Tente de novo.");
        }

        logs.Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData(UrlEncoded, "")]
    [InlineData(null, "")]
    [InlineData(UrlEncoded, "outro=1")]
    [Trait("Spec", "SPEC-0024:IT-02")]
    public async Task Formulario_sem_o_que_importa_e_recusado_pela_tela_com_422(string? type, string body)
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.ConfigureServices(services => services.RecordEverything(logs)));
        using var phone = await site.EnterAsync(12);

        var entry = await phone.SendBodyAsync("/b/rock", type, body);
        var request = await phone.SendBodyAsync("/b/rock/pedidos", type, body);

        logs.Errors.Should().BeEmpty();
        entry.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, EntryErrors.ComandaOutOfRange.Message);
        request.ShouldRefuse(QueueErrors.MediaNotFound.Message);
    }
}
