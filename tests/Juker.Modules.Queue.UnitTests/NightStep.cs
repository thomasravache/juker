namespace Juker.Modules.Queue.UnitTests;

/// <summary>Um passo da noite. A comanda só vale para pedir, sair, votar e bloquear; o fim, para a música que toca.</summary>
/// <param name="Place">Qual dos pedidos da comanda sai ou recebe o voto: 0 é o mais antigo. Se ela tem menos, vale o último.</param>
/// <param name="Score">O saldo com que o pedido votado fica.</param>
internal sealed record NightStep(NightAction Action, int Comanda, NightEnd End, int Minutes, int Place = 0, int Score = 0)
{
    public override string ToString() => $"+{Minutes}min " + Action switch
    {
        NightAction.Request => $"{Comanda} pede",
        NightAction.Leave => $"{Comanda} tira a {Place + 1}ª",
        NightAction.Next => $"{End}, começa a próxima",
        NightAction.Vote => $"a {Place + 1}ª da {Comanda} fica com {Score}",
        NightAction.Block => $"{Comanda} bloqueada",
        _ => $"{End}",
    };
}
