using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.ListSearchMisses;

internal sealed class ListSearchMissesHandler(CatalogDbContext db) : IQueryHandler<ListSearchMissesQuery, IReadOnlyList<SearchMiss>>
{
    // Letra por letra: a ordem não pode depender do idioma em que o banco foi criado.
    private const string LetterByLetter = "C";

    public async Task<Result<IReadOnlyList<SearchMiss>>> Handle(ListSearchMissesQuery query, CancellationToken ct) =>
        Result<IReadOnlyList<SearchMiss>>.Success(await db.MissedSearches
            .Where(missed => missed.Night == query.Night)
            .OrderByDescending(missed => missed.Times)
            .ThenBy(missed => EF.Functions.Collate(missed.Text, LetterByLetter))
            .Take(query.Limit)
            .Select(missed => new SearchMiss(missed.Text, missed.Times))
            .ToListAsync(ct)
            .ConfigureAwait(false));
}
