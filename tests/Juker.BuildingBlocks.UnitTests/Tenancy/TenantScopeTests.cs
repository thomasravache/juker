using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.SharedKernel;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Tenancy;

[Trait("Category", "Unit")]
public sealed class TenantScopeTests
{
    [Fact]
    [Trait("Spec", "SPEC-0033:UT-02")]
    public void O_bar_e_escolhido_uma_vez_e_trocar_de_bar_e_erro()
    {
        var barA = new VenueId(Guid.NewGuid());
        var barB = new VenueId(Guid.NewGuid());

        // Dado um escopo novo, sem bar
        var scope = new TenantScope();
        scope.VenueId.Should().BeNull();

        // Quando o bar A é escolhido, e escolhido outra vez, então ele vale e a repetição não muda nada
        scope.Use(barA);
        scope.VenueId.Should().Be(barA);
        scope.Use(barA);
        scope.VenueId.Should().Be(barA);

        // Quando outro bar é escolhido, então é erro com o id do bar atual, que continua valendo
        var change = () => scope.Use(barB);
        change.Should().ThrowExactly<InvalidOperationException>().WithMessage($"Esta requisição já está no bar {barA.Value}.");
        scope.VenueId.Should().Be(barA);
    }
}
