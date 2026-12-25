using System.Security.Cryptography;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Domain;

/// <summary>O segredo de um bar, de onde saem o código e o passe da TV.</summary>
internal sealed class VenueSecret : ITenantScoped
{
    private const int Size = 32;

    private VenueSecret()
    {
    }

    public VenueSecret(VenueId venueId)
    {
        VenueId = venueId;
        Renew();
    }

    public VenueId VenueId { get; private set; }

    public byte[] Value { get; private set; } = null!;

    /// <summary>Sorteia outro: o código e o passe de antes deixam de valer.</summary>
    public void Renew() => Value = RandomNumberGenerator.GetBytes(Size);
}
