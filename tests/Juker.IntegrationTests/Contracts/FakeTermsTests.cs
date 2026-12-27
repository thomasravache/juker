using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>Os termos de uso no dublê dos bares (SPEC-0047, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class FakeTermsTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task FakeVenues_nasce_com_os_termos_aceitos_e_guarda_so_o_primeiro_aceite()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado dois bares do dublê, que nascem com o aceite
        await using var host = new FakesHost(db);
        var ana = new StaffIdentity(Guid.NewGuid(), host.Venue, "Ana");
        var beto = new StaffIdentity(Guid.NewGuid(), host.Venue, "Beto");
        var other = await host.Venues.GetTermsAsync(host.OtherVenue, ct);
        other.Accepted.Should().BeTrue();
        (await host.Venues.GetTermsAsync(host.Venue, ct)).Accepted.Should().BeTrue();

        // Quando um deles volta a ser novo, então só uma versão em vigor é aceita
        host.Venues.ForgetTerms(host.Venue);
        var none = new VenueTerms(VenueTerms.CurrentVersion, AcceptedBy: null, AcceptedAt: null);
        (await host.Venues.GetTermsAsync(host.Venue, ct)).Should().Be(none);
        (await host.Venues.AcceptTermsAsync(ana, VenueTerms.CurrentVersion - 1, ct)).Error.Should().Be(
            new Error("TERMS_OUTDATED", "O texto mudou. Leia de novo antes de aceitar.", ErrorType.Conflict));
        (await host.Venues.GetTermsAsync(host.Venue, ct)).Should().Be(none);

        // E vale o aceite da Ana, também depois do Beto
        var accepted = new VenueTerms(VenueTerms.CurrentVersion, "Ana", host.Time.GetUtcNow());
        (await host.Venues.AcceptTermsAsync(ana, VenueTerms.CurrentVersion, ct)).Error.Should().BeNull();
        host.Time.Advance(TimeSpan.FromMinutes(5));
        (await host.Venues.AcceptTermsAsync(beto, VenueTerms.CurrentVersion, ct)).Error.Should().BeNull();
        (await host.Venues.GetTermsAsync(host.Venue, ct)).Should().Be(accepted);
        (await host.Venues.GetTermsAsync(host.OtherVenue, ct)).Should().Be(other);

        // E bar que não existe é erro de quem preparou o teste
        var unknown = () => host.Venues.GetTermsAsync(new VenueId(Guid.NewGuid()), ct);
        await unknown.Should().ThrowAsync<InvalidOperationException>();
    }
}
