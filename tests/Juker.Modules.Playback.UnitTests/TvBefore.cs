using Juker.Modules.Queue.Contracts;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>Como o bar estava antes de uma batida, e o que ela respondeu.</summary>
internal sealed record TvBefore(QueueItem? Now, int Starts, int Finished, int OffCatalog, BarAnswer Answer);
