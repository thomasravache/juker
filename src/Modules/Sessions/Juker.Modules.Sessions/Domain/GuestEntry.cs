using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Domain;

/// <summary>
/// Uma entrada aceita. A linha fica depois que a sessão acaba, porque é por ela que se contam os números do aparelho na noite.
/// </summary>
internal sealed class GuestEntry : ITenantScoped
{
    private GuestEntry()
    {
    }

    public GuestEntry(VenueId venueId, DateOnly night, int comanda, Guid deviceId, byte[] tokenHash, DateTimeOffset enteredAt)
    {
        VenueId = venueId;
        Night = night;
        Comanda = comanda;
        DeviceId = deviceId;
        TokenHash = tokenHash;
        EnteredAt = enteredAt;
    }

    /// <summary>Dado pelo banco, em ordem de chegada: duas entradas podem ter o mesmo horário.</summary>
    public long Id { get; private set; }

    public VenueId VenueId { get; private set; }

    public DateOnly Night { get; private set; }

    public int Comanda { get; private set; }

    public Guid DeviceId { get; private set; }

    /// <summary>O hash do código da sessão; nulo quando ela foi encerrada, e aí nenhum código a acha mais.</summary>
    public byte[]? TokenHash { get; private set; }

    public DateTimeOffset EnteredAt { get; private set; }
}
