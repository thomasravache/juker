namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>A playlist ou o canal que <c>--source</c> aponta.</summary>
/// <param name="Code">O código da playlist ou do canal, ou o nome do canal com o <c>@</c>.</param>
public sealed record VideoList(VideoListKind Kind, string Code);
