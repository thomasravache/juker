using Juker.SharedKernel;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Entidade de bar com um objeto que mora na mesma tabela, para os nomes no banco.</summary>
public sealed class NamingItem : ITenantScoped
{
    public Guid Id { get; init; }

    public VenueId VenueId { get; init; }

    public NamingSettings Settings { get; init; } = new();
}
