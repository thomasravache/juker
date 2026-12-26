#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0014): lança NotImplementedException até a implementação
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog;

/// <summary>
/// O <see cref="IExternalCatalog"/> das telas. Fica separado do <see cref="CatalogFacade"/>, que a Queue usa: este aqui é que
/// pergunta à Queue se a comanda está bloqueada (SPEC-0014, seção 4).
/// </summary>
internal sealed class ExternalCatalog : IExternalCatalog
{
    public bool IsConfigured => throw new NotImplementedException();

    public Task<bool> IsEnabledAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task SetEnabledAsync(VenueId venue, bool enabled, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<int> CountSearchesLeftAsync(GuestIdentity guest, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result<ExternalResults>> SearchAsync(GuestIdentity guest, string text, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<ExternalResults?> FindSearchAsync(GuestIdentity guest, Guid searchId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
