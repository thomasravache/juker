namespace Juker.Modules.Queue.UnitTests;

/// <summary>Um passo da noite. A comanda só vale para pedir e sair; o fim, para a música que toca.</summary>
internal sealed record NightStep(NightAction Action, int Comanda, NightEnd End, int Minutes)
{
    public override string ToString() => $"+{Minutes}min " + Action switch
    {
        NightAction.Request => $"{Comanda} pede",
        NightAction.Leave => $"{Comanda} tira",
        NightAction.Next => $"{End}, começa a próxima",
        _ => $"{End}",
    };
}
