using Juker.SharedKernel;

namespace Juker.Infrastructure;

/// <summary>O bar da requisição (ADR-0022): um por escopo de DI, escolhido uma vez e nunca trocado.</summary>
public sealed class TenantScope : ITenantContext
{
    public VenueId? VenueId { get; private set; }

    /// <summary>Prende o escopo a este bar; repetir o mesmo bar não faz nada, e outro bar é erro.</summary>
    public void Use(VenueId venue)
    {
        if (VenueId is { } current && current != venue)
        {
            throw new InvalidOperationException($"Esta requisição já está no bar {current.Value}.");
        }

        VenueId = venue;
    }
}
