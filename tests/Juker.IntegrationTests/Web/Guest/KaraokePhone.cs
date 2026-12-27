using System.Net;
using AwesomeAssertions;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O "Modo karaokê" no celular de quem está no Bar do Rock (SPEC-0017, seção 6).</summary>
internal static class KaraokePhone
{
    public const string Cookie = "juker-karaoke";
    public const string Mode = "Modo karaokê";
    public const string Sing = "Cantar esta";
    public const string SearchOutside = "Não achou? Procurar no YouTube";
    public const string SearchKaraokeOutside = "Procurar karaokê no YouTube";
    public const string NoVersion = "Ainda não temos a versão karaokê dessa música. Para ver os clipes, desligue o Modo karaokê.";

    private const string Buscar = "/b/rock/buscar";

    /// <summary>Liga ou desliga o modo, que tem de voltar para Buscar sem texto.</summary>
    public static async Task<GuestPage> SetKaraokeAsync(this GuestPhone phone, bool on) =>
        (await phone.SendAsync("/b/rock/karaoke", ("ligado", on ? 1 : 0), ("q", ""))).ShouldGoTo(Buscar);

    /// <summary>Abre Buscar, com o texto se houver um, e confere o estado do modo na tela.</summary>
    public static async Task<GuestPage> OpenSearchAsync(this GuestPhone phone, bool karaoke, string? query = null)
    {
        var page = (await phone.GetAsync(query is null ? Buscar : $"{Buscar}?q={Uri.EscapeDataString(query)}")).ShouldBeOk();
        page.SwitchState(Mode).Should().Be(karaoke ? "true" : "false");
        return page;
    }

    /// <summary>Procura no YouTube, no modo em que o aparelho está, e devolve o endereço da página de resultados.</summary>
    public static async Task<string> SearchYouTubeAsync(this GuestPhone phone, string text)
    {
        var sent = await phone.SendAsync("/b/rock/youtube", ("q", text));
        sent.Status.Should().Be(HttpStatusCode.SeeOther, "a busca por {0} dá certo. A página diz: {1}", text, sent.Text);
        return sent.Location.Should().StartWith("/b/rock/youtube/").And.Subject;
    }

    /// <summary>O código da busca que está no fim do endereço da página de resultados.</summary>
    public static string SearchIn(string results) => results[(results.LastIndexOf('/') + 1)..];
}
