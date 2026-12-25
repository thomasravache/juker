using Juker.SharedKernel;

namespace Juker.Modules.Venues.Domain;

/// <summary>Uma pessoa da equipe de um bar.</summary>
internal sealed class StaffMember : ITenantScoped
{
    private StaffMember()
    {
    }

    public StaffMember(Guid id, VenueId venueId, string userName, string name)
    {
        Id = id;
        VenueId = venueId;
        UserName = userName;
        Name = name;
    }

    public Guid Id { get; private set; }

    public VenueId VenueId { get; private set; }

    /// <summary>Único no Juker inteiro: na entrada, é só por ele que se acha o bar.</summary>
    public string UserName { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string PasswordHash { get; private set; } = null!;

    /// <summary>Muda a cada senha. Só valem as sessões abertas com a senha de agora.</summary>
    public Guid PasswordId { get; private set; }

    public void Rename(string name) => Name = name;

    public void SetPassword(Guid passwordId, string passwordHash)
    {
        PasswordId = passwordId;
        PasswordHash = passwordHash;
    }
}
