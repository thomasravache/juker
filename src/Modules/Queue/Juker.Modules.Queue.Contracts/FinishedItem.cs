using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Queue.Contracts;

/// <summary>Um pedido da comanda que já acabou nesta noite.</summary>
public sealed record FinishedItem(Guid RequestId, MediaItem Media, FinishReason Reason, DateTimeOffset FinishedAt);
