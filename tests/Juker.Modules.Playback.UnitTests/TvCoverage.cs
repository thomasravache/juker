using AwesomeAssertions;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>Conta o que as noites geradas exercitaram: sem estes casos, as propriedades valeriam à toa.</summary>
internal sealed class TvCoverage(params string[] cases)
{
    private readonly Dictionary<string, int> _seen = cases.ToDictionary(name => name, _ => 0, StringComparer.Ordinal);

    public void Count(string name, bool happened) => _seen[name] += happened ? 1 : 0;

    public void ShouldHaveEveryCase() => _seen.Should().AllSatisfy(seen =>
        seen.Value.Should().BeGreaterThan(100, "as noites geradas precisam ter bastante de: {0}", seen.Key));
}
