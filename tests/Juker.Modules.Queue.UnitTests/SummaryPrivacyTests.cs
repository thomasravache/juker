using System.Reflection;
using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>O resumo só tem totais, títulos e textos: nada diz quem pediu ou procurou (SPEC-0039, AB-03).</summary>
[Trait("Category", "Unit")]
public sealed class SummaryPrivacyTests
{
    private static readonly string[] ForbiddenNames = ["Comanda", "DeviceId"];
    private static readonly Type[] ForbiddenTypes = [typeof(QueueItem), typeof(FinishedItem), typeof(GuestIdentity)];

    [Theory]
    [InlineData(typeof(NightSummary))]
    [InlineData(typeof(RequestedSong))]
    [InlineData(typeof(SearchMiss))]
    [Trait("Spec", "SPEC-0039:UT-06")]
    public void Nenhuma_propriedade_do_resumo_diz_a_comanda_ou_o_aparelho(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

        properties.Should().NotBeEmpty();
        properties.Select(property => property.Name).Should().NotContain(ForbiddenNames);
        properties.SelectMany(property => TypesIn(property.PropertyType)).Should().NotContain(ForbiddenTypes);
    }

    // O tipo e o que ele leva dentro: o item de uma lista também conta.
    private static IEnumerable<Type> TypesIn(Type type) => type.GetGenericArguments().SelectMany(TypesIn).Prepend(type);
}
