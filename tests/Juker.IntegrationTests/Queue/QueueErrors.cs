using Juker.SharedKernel;

namespace Juker.IntegrationTests.Queue;

/// <summary>As recusas da fila e do bloqueio (SPEC-0018, seção 6) e as do voto (SPEC-0019, seção 6).</summary>
internal static class QueueErrors
{
    public static readonly Error RequestsPaused = new("REQUESTS_PAUSED", "O bar pausou os pedidos por enquanto.", ErrorType.Forbidden);

    public static readonly Error ComandaBlocked = new(
        "COMANDA_BLOCKED",
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
        ErrorType.Forbidden);

    public static readonly Error MediaNotFound = new("MEDIA_NOT_FOUND", "Não achamos essa música.", ErrorType.NotFound);

    public static readonly Error MediaUnavailable =
        new("MEDIA_UNAVAILABLE", "Essa música não está disponível agora.", ErrorType.BusinessRule);

    public static readonly Error MediaTooLong =
        new("MEDIA_TOO_LONG", "Essa música passa do limite de duração do bar.", ErrorType.BusinessRule);

    public static readonly Error PlayingNow = new("ALREADY_IN_QUEUE", "Essa música está tocando agora.", ErrorType.Conflict);

    public static readonly Error RequestedByOther =
        new("ALREADY_IN_QUEUE", "Outra comanda já pediu essa música. Ela está na fila.", ErrorType.Conflict);

    public static readonly Error RecentlyPlayed = new(
        "RECENTLY_PLAYED", "Essa música já passou pela TV há pouco. Tente de novo mais tarde.", ErrorType.BusinessRule);

    public static readonly Error RequestNotFound = new("REQUEST_NOT_FOUND", "Esse pedido não existe.", ErrorType.NotFound);

    public static readonly Error NotWaiting = new("NOT_WAITING", "Essa música não está mais esperando.", ErrorType.Conflict);

    public static readonly Error ComandaOutOfRange = new("COMANDA_OUT_OF_RANGE", "Comanda inválida.", ErrorType.Validation);

    public static readonly Error VoteValueInvalid = new("VOTE_VALUE_INVALID", "Voto inválido.", ErrorType.Validation);

    public static readonly Error VoteOwn = new("VOTE_OWN", "Não dá para votar na música da sua comanda.", ErrorType.Forbidden);

    /// <param name="waiting">Quantas músicas da comanda esperam, como o texto as escreve: "3 músicas" ou "1 música".</param>
    public static Error ComandaLimit(string waiting) => new(
        "COMANDA_LIMIT_REACHED",
        $"Sua comanda já tem {waiting} esperando. Quando uma tocar, dá para pedir outra. Não foi você? Fale com a equipe do bar.",
        ErrorType.BusinessRule);
}
