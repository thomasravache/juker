using Juker.SharedKernel;

namespace Juker.Modules.Queue.Domain;

/// <summary>O voto de uma comanda no pedido de outra: um só, de qualquer aparelho dela. Tirar o voto apaga a linha.</summary>
internal sealed class Vote : ITenantScoped
{
    private Vote()
    {
    }

    public Vote(SongRequest request, int comanda, int value)
    {
        RequestId = request.Id;
        VenueId = request.VenueId;
        Night = request.Night;
        Comanda = comanda;
        Value = value;
    }

    public Guid RequestId { get; private set; }

    public VenueId VenueId { get; private set; }

    /// <summary>A do pedido, que é também a de quem votou: só se vota no que espera nela.</summary>
    public DateOnly Night { get; private set; }

    public int Comanda { get; private set; }

    /// <summary>1 a favor, -1 contra.</summary>
    public int Value { get; private set; }

    public void ChangeTo(int value) => Value = value;

    /// <summary>Se este voto tira o pedido da fila: só o que baixa o saldo tira, e ele tem de chegar ao limite do bar.</summary>
    /// <param name="previous">O voto que a comanda tinha neste pedido; 0 é nenhum.</param>
    /// <param name="value">O voto de agora; 0 é tirar.</param>
    /// <param name="score">O saldo do pedido, já com o voto de agora.</param>
    /// <param name="votesToRemove">O limite do bar; 0 desliga.</param>
    public static bool TakesOut(int previous, int value, int score, int votesToRemove) =>
        votesToRemove > 0 && value < previous && score <= -votesToRemove;
}
