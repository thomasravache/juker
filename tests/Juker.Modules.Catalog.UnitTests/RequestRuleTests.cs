using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>O que o cliente pode pedir num bar com e sem karaokê: os cinco tipos nos dois estados (SPEC-0055, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0055:UT-01")]
public sealed class RequestRuleTests
{
    private static readonly VenueRules WithKaraoke = new() { ComandaMin = 1, ComandaMax = 300, Karaoke = true };
    private static readonly VenueRules WithoutKaraoke = WithKaraoke with { Karaoke = false };

    public static TheoryData<MediaKind> Kinds => [.. Enum.GetValues<MediaKind>()];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Com_karaoke_todo_tipo_pode_ser_pedido(MediaKind kind) =>
        RequestRule.Allows(Songs.Known(Songs.Song("Evidências", "Banda Juker", kind)), WithKaraoke).Should().BeTrue();

    [Theory]
    [InlineData(MediaKind.Clip, true)]
    [InlineData(MediaKind.Karaoke, false)]
    [InlineData(MediaKind.Lyric, true)]
    [InlineData(MediaKind.Live, true)]
    [InlineData(MediaKind.Other, true)]
    public void Sem_karaoke_so_a_versao_karaoke_nao_pode(MediaKind kind, bool isAllowed) =>
        RequestRule.Allows(Songs.Known(Songs.Song("Evidências", "Banda Juker", kind)), WithoutKaraoke).Should().Be(isAllowed);

    // O tipo é escolhido por uma pessoa: a palavra no título não diz nada (ADR-0024).
    [Fact]
    public void Sem_karaoke_o_clipe_com_a_palavra_no_titulo_continua_podendo() =>
        RequestRule.Allows(Songs.Known(Songs.Song("Evidências (Karaokê)", "Canal do Karaokê")), WithoutKaraoke).Should().BeTrue();
}
