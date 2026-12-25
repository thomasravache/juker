using Juker.SharedKernel;

namespace TestModules.Outbox.Plain;

/// <summary>Entidade de bar do módulo sem outbox; a removida continua na tabela, escondida pelo filtro do módulo.</summary>
public sealed class PlainItem : Entity<Guid>, ITenantScoped
{
    private PlainItem()
    {
    }

    public PlainItem(VenueId venueId, string name, bool removed = false)
        : base(Guid.NewGuid())
    {
        VenueId = venueId;
        Name = name;
        Removed = removed;
    }

    public VenueId VenueId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool Removed { get; private set; }
}
