using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Features.AcceptTerms;
using Juker.Modules.Venues.Features.FindVenue;
using Juker.Modules.Venues.Features.GetTerms;
using Juker.Modules.Venues.Features.GetVenueRules;
using Juker.Modules.Venues.Features.SaveSettings;
using Juker.SharedKernel;

namespace Juker.Modules.Venues;

/// <summary>
/// O <see cref="IVenuesModule"/> dos outros módulos. Só os termos de uso definem o bar da requisição: nas outras, é por aqui
/// que quem chama descobre qual é, e a tabela de bares não tem o filtro.
/// </summary>
internal sealed class VenuesFacade(
    TenantScope tenant,
    IQueryHandler<FindVenueBySlugQuery, VenueInfo?> findBySlug,
    IQueryHandler<FindVenueByIdQuery, VenueInfo?> findById,
    IQueryHandler<GetVenueRulesQuery, VenueRules> getRules,
    ICommandHandler<SaveSettingsCommand, bool> saveSettings,
    IQueryHandler<GetTermsQuery, VenueTerms> getTerms,
    ICommandHandler<AcceptTermsCommand, bool> acceptTerms) : IVenuesModule
{
    public async Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken) =>
        (await findBySlug.Handle(new FindVenueBySlugQuery(slug), cancellationToken).ConfigureAwait(false)).Value;

    public async Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken) =>
        (await findById.Handle(new FindVenueByIdQuery(venue), cancellationToken).ConfigureAwait(false)).Value;

    public async Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken) =>
        (await getRules.Handle(new GetVenueRulesQuery(venue), cancellationToken).ConfigureAwait(false)).Value;

    public async Task<Result> UpdateAsync(StaffIdentity staff, VenueSettings settings, CancellationToken cancellationToken) =>
        await saveSettings.Handle(new SaveSettingsCommand(staff, settings), cancellationToken).ConfigureAwait(false);

    public async Task<VenueTerms> GetTermsAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await getTerms.Handle(new GetTermsQuery(), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<Result> AcceptTermsAsync(StaffIdentity staff, int version, CancellationToken cancellationToken)
    {
        tenant.Use(staff.Venue);
        return await acceptTerms.Handle(new AcceptTermsCommand(staff, version), cancellationToken).ConfigureAwait(false);
    }
}
