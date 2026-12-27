using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Uma busca que saiu do servidor, também a nova tentativa. É por elas que a cota é contada.</summary>
internal sealed class SentSearch(Guid id, VenueId venueId, DateTimeOffset sentAt) : ITenantScoped
{
    public Guid Id { get; private set; } = id;

    /// <summary>O bar que fez a chamada.</summary>
    public VenueId VenueId { get; private set; } = venueId;

    public DateTimeOffset SentAt { get; private set; } = sentAt;

    /// <summary>Se a resposta foi que a cota do dia acabou.</summary>
    public bool QuotaEnded { get; private set; }
}
