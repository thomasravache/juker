namespace Juker.Web.UnitTests.Guest;

/// <summary>Os textos da seção 6 da SPEC-0024 que mais de um teste confere, letra por letra.</summary>
internal static class GuestTexts
{
    public const string Blocked =
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.";

    public const string RequestsPaused = "O bar pausou os pedidos por enquanto.";
    public const string MusicPaused = "A música está pausada pelo bar.";
    public const string TvOffline = "A TV está sem conexão. A fila continua guardada.";
    public const string LongQueue = "A fila está longa: mais de 1 h 30 de espera.";
    public const string AfterOthers = "Toca depois que as outras comandas tiverem a vez.";
    public const string MayChange = "A posição pode mudar: quem ainda não ouviu nenhuma música passa na frente.";
    public const string FairRule = "Uma música de cada comanda por rodada. Ninguém paga para passar na frente.";
    public const string EmptyQueue = "A fila está vazia. Peça a primeira!";
    public const string Credit = "Vídeos do YouTube";
}
