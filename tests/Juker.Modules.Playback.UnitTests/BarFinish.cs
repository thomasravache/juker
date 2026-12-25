using Juker.Modules.Queue.Contracts;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>Uma música que acabou no <see cref="TvBar"/>.</summary>
internal sealed record BarFinish(QueueItem Item, FinishReason Reason);
