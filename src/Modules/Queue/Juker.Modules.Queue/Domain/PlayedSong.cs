using Juker.Modules.Queue.Contracts;

namespace Juker.Modules.Queue.Domain;

/// <summary>Uma música que começou, de comanda ou da casa.</summary>
/// <param name="FinishedAt">Quando acabou; nulo na que toca agora.</param>
/// <param name="Reason">Como acabou; nulo na que toca agora.</param>
/// <param name="Duration">A duração da própria música.</param>
public sealed record PlayedSong(DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, FinishReason? Reason, TimeSpan Duration);
