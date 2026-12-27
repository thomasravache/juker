using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>O que voltou de uma busca de vídeos.</summary>
/// <param name="Videos">Os vídeos, na ordem da fonte e sem repetição, ou nulo se a busca falhou.</param>
/// <param name="QuotaEnded">Se a fonte recusou a busca porque a cota do dia acabou.</param>
internal sealed record VideoSearchAnswer(IReadOnlyList<ListedVideo>? Videos, bool QuotaEnded = false);
