using Juker.SharedKernel;

namespace Juker.Modules.Venues.Domain;

/// <summary>Uma sessão aberta no painel. Do código dela só se guarda o hash.</summary>
internal sealed class PanelSession : ITenantScoped
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    private PanelSession()
    {
    }

    public PanelSession(byte[] tokenHash, StaffMember person, DateTimeOffset now)
    {
        TokenHash = tokenHash;
        StaffId = person.Id;
        VenueId = person.VenueId;
        PasswordId = person.PasswordId;
        ExpiresAt = now + Lifetime;
    }

    public byte[] TokenHash { get; private set; } = null!;

    public Guid StaffId { get; private set; }

    public VenueId VenueId { get; private set; }

    /// <summary>A senha com que a pessoa entrou: quando ela é trocada, a sessão deixa de valer.</summary>
    public Guid PasswordId { get; private set; }

    /// <summary>Neste instante a sessão já não vale.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>A sessão continua valendo com a senha que a pessoa acabou de trocar por ela.</summary>
    public void KeepAfterChange(StaffMember person) => PasswordId = person.PasswordId;
}
