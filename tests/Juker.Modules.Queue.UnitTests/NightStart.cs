namespace Juker.Modules.Queue.UnitTests;

/// <summary>Um começo no histórico da noite.</summary>
/// <param name="Request">O pedido que começou.</param>
/// <param name="At">Quando.</param>
/// <param name="OthersWaited">Se outra comanda esperava naquela hora.</param>
/// <param name="End">Como acabou; nulo enquanto toca.</param>
internal sealed record NightStart(NightRequest Request, DateTimeOffset At, bool OthersWaited, NightEnd? End)
{
    public int Comanda => Request.Comanda;

    /// <summary>Falso só para a que falhou.</summary>
    public bool Counts => End != NightEnd.Failed;
}
