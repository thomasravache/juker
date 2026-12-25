using Juker.Modules.Queue.Contracts;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>Uma música que começou no <see cref="TvBar"/> e se ela foi pedida com a da casa na frente.</summary>
internal sealed record BarStart(QueueItem Item, bool HouseFirst);
