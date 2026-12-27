using Juker.SharedKernel;

namespace Juker.Modules.Venues.Domain;

/// <summary>O aceite dos termos de uso por um bar, um para cada versão (SPEC-0047). Quem o grava é o <c>AcceptTermsAsync</c> do contexto.</summary>
internal sealed class TermsAcceptance : ITenantScoped
{
    private TermsAcceptance()
    {
    }

    public VenueId VenueId { get; private set; }

    public int Version { get; private set; }

    /// <summary>O nome de quem aceitou, como era na hora: é a prova do bar, e não muda se a pessoa trocar de nome.</summary>
    public string AcceptedBy { get; private set; } = null!;

    public DateTimeOffset AcceptedAt { get; private set; }
}
