using Juker.Modules.Queue.Contracts;

namespace Juker.Modules.Playback.Domain;

/// <summary>O que fazer depois de uma batida, nesta ordem: encerrar, marcar no catálogo, começar a próxima e guardar o estado.</summary>
public sealed record PlayerDecision
{
    /// <summary>Como encerrar a música atual; nulo se ela continua.</summary>
    public FinishReason? Finish { get; init; }

    /// <summary>As músicas (<c>MediaId</c>) que saem do catálogo.</summary>
    public IReadOnlyList<Guid> Unplayable { get; init; } = [];

    /// <summary>Se é para começar a próxima.</summary>
    public bool StartNext { get; init; }

    /// <summary>Se a da casa vem antes dos pedidos. Só vale com <see cref="StartNext"/>.</summary>
    public bool HouseFirst { get; init; }

    /// <summary>Se a TV avisou um fim cedo demais, que só vai para o log.</summary>
    public bool EndIgnored { get; init; }

    public required PlayerState State { get; init; }
}
