using Juker.Infrastructure.Telemetry;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Alerts;

/// <summary>O que o teste manda quebrar no host.</summary>
internal sealed class BrokenServices
{
    // Uma mensagem para cada um, para o teste saber qual deles chegou ao log.
    public const string VenuesReason = "o módulo dos bares quebrou";
    public const string StatusReason = "a situação da TV quebrou";
    public const string ListReason = "a lista de bares quebrou";

    /// <summary>Se o <see cref="IVenuesModule"/> lança.</summary>
    public bool Venues { get; set; }

    /// <summary>O bar cuja situação da TV não pode ser lida.</summary>
    public VenueId? StatusOf { get; set; }

    public IVenuesModule Wrap(IVenuesModule inner) => new BrokenVenues(this, inner);

    public IPlaybackModule Wrap(IPlaybackModule inner) => new BrokenStatus(this, inner);

    private sealed class BrokenVenues(BrokenServices broken, IVenuesModule inner) : IVenuesModule
    {
        private IVenuesModule Inner => broken.Venues ? throw new InvalidOperationException(VenuesReason) : inner;

        public Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken) => Inner.FindBySlugAsync(slug, cancellationToken);

        public Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken) => Inner.FindAsync(venue, cancellationToken);

        public Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken) => Inner.GetRulesAsync(venue, cancellationToken);

        public Task<Result> UpdateAsync(StaffIdentity staff, VenueSettings settings, CancellationToken cancellationToken) =>
            Inner.UpdateAsync(staff, settings, cancellationToken);

        public Task<VenueTerms> GetTermsAsync(VenueId venue, CancellationToken cancellationToken) => Inner.GetTermsAsync(venue, cancellationToken);

        public Task<Result> AcceptTermsAsync(StaffIdentity staff, int version, CancellationToken cancellationToken) =>
            Inner.AcceptTermsAsync(staff, version, cancellationToken);
    }

    private sealed class BrokenStatus(BrokenServices broken, IPlaybackModule inner) : IPlaybackModule
    {
        public Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken) =>
            broken.StatusOf == venue ? throw new InvalidOperationException(StatusReason) : inner.GetStatusAsync(venue, cancellationToken);

        public Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken) =>
            inner.SetPausedAsync(venue, paused, cancellationToken);

        public Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) =>
            inner.SkipAsync(venue, requestId, cancellationToken);

        public Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken) => inner.ConnectTvAsync(venue, cancellationToken);

        public Task DisconnectTvAsync(VenueId venue, CancellationToken cancellationToken) => inner.DisconnectTvAsync(venue, cancellationToken);

        public Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken) => inner.FindTvAsync(token, cancellationToken);
    }

    /// <summary>A lista de bares que nunca responde.</summary>
    public sealed class NoVenues : IConnectedVenues
    {
        public Task<IReadOnlyList<VenueId>> ListAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(ListReason);
    }
}
