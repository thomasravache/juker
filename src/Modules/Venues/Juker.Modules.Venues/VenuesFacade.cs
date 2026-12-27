#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0047): GetTermsAsync lança NotImplementedException até a implementação
using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Features.FindVenue;
using Juker.Modules.Venues.Features.GetVenueRules;
using Juker.Modules.Venues.Features.SaveSettings;
using Juker.SharedKernel;

namespace Juker.Modules.Venues;

/// <summary>
/// O <see cref="IVenuesModule"/> dos outros módulos. Não define o bar da requisição: é por aqui que quem chama descobre
/// qual é, e a tabela de bares não tem o filtro.
/// </summary>
internal sealed class VenuesFacade(
    IQueryHandler<FindVenueBySlugQuery, VenueInfo?> findBySlug,
    IQueryHandler<FindVenueByIdQuery, VenueInfo?> findById,
    IQueryHandler<GetVenueRulesQuery, VenueRules> getRules,
    ICommandHandler<SaveSettingsCommand, bool> saveSettings) : IVenuesModule
{
    public async Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken) =>
        (await findBySlug.Handle(new FindVenueBySlugQuery(slug), cancellationToken).ConfigureAwait(false)).Value;

    public async Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken) =>
        (await findById.Handle(new FindVenueByIdQuery(venue), cancellationToken).ConfigureAwait(false)).Value;

    public async Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken) =>
        (await getRules.Handle(new GetVenueRulesQuery(venue), cancellationToken).ConfigureAwait(false)).Value;

    public async Task<Result> UpdateAsync(StaffIdentity staff, VenueSettings settings, CancellationToken cancellationToken) =>
        await saveSettings.Handle(new SaveSettingsCommand(staff, settings), cancellationToken).ConfigureAwait(false);

    public Task<VenueTerms> GetTermsAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    // Esqueleto (SPEC-0047): ainda não grava nada. Não lança porque o preparo dos testes que já existem aceita os termos.
    public Task<Result> AcceptTermsAsync(StaffIdentity staff, int version, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success());
}
