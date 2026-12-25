using System.Net;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Juker.TestKit;
using Net.Codecrete.QrCodeGenerator;
using Xunit;

namespace Juker.IntegrationTests.Playback;

[Trait("Category", "Integration")]
public sealed class QrCodeTests(PostgresFixture db)
{
    [Theory]
    [InlineData("https://juker.exemplo", "https://juker.exemplo", "juker.exemplo")]
    [InlineData("https://juker.exemplo:8443", "https://juker.exemplo:8443", "juker.exemplo:8443")]
    //// O endereço é o da configuração mesmo que a TV tenha aberto o site por outro.
    [InlineData("https://juker.exemplo", "http://localhost", "juker.exemplo")]
    //// Sem a chave, valem o host e a porta da requisição.
    [InlineData(null, "http://localhost:5080", "localhost:5080")]
    [InlineData(null, "http://localhost", "localhost")]
    //// Em branco, a chave vale como ausente.
    [InlineData("", "http://localhost:5080", "localhost:5080")]
    [InlineData("  ", "http://localhost:5080", "localhost:5080")]
    [Trait("Spec", "SPEC-0020:IT-05")]
    public async Task QR_leva_ao_endereco_do_bar_com_o_passe_e_muda_com_o_codigo(string? publicUrl, string site, string address)
    {
        await using var host = new PlaybackHost(db, publicUrl: publicUrl);
        using var tv = await host.OpenTvAsync(host.Rock, site);

        // Quando a TV pede o QR, então ele é o desenho do endereço do bar com o passe
        var before = await ShouldBeRightAsync();

        // Quando o bar recomeça, ou o código troca sozinho, então o endereço da imagem e o desenho mudam
        await host.Sessions.ResetAsync(host.Rock.Id, TestContext.Current.CancellationToken);
        var reset = await ShouldBeRightAsync();
        reset.Should().NotBe(before);
        host.Advance(TimeSpan.FromMinutes(15).TotalSeconds);
        (await ShouldBeRightAsync()).Should().NotBe(reset);

        async Task<(string Url, string Drawing)> ShouldBeRightAsync()
        {
            var pass = (await host.Sessions.GetPinAsync(host.Rock.Id, TestContext.Current.CancellationToken)).Pass;
            var reply = await tv.IdleAsync();
            reply.Address.Should().Be($"{address}/b/rock");
            var version = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(pass)))[..8];
            reply.QrUrl.Should().Be($"/api/v1/tv/qr.svg?v={version}");

            var expected = QrCode.EncodeText($"{(string.IsNullOrWhiteSpace(publicUrl) ? site : publicUrl)}/b/rock#k={pass}", QrCode.Ecc.Medium).ToSvgString(border: 4);
            var drawing = await DrawingAsync(tv, reply.QrUrl);
            drawing.Should().Be(expected);
            (await DrawingAsync(tv, "/api/v1/tv/qr.svg?v=qualquer")).Should().Be(expected, "a rota ignora o v");
            (await DrawingAsync(tv, "/api/v1/tv/qr.svg")).Should().Be(expected);
            return (reply.QrUrl, drawing);
        }
    }

    private static async Task<string> DrawingAsync(TvClient tv, string path)
    {
        using var response = await tv.GetQrAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/svg+xml");
        response.Headers.CacheControl!.ToString().Should().Be("no-store");
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
