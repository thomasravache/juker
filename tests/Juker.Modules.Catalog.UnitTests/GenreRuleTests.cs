using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>
/// A tabela "O que o cliente pode pedir" (SPEC-0057, seção 6), linha por linha, em três bares: um sem gênero escolhido, um de Rock e
/// um de Rock e Pop. Cada linha vale com o karaokê ligado e desligado.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0057:UT-01")]
public sealed class GenreRuleTests
{
    private static readonly VenueRules AnyGenre = new() { ComandaMin = 1, ComandaMax = 300 };
    private static readonly VenueRules Rock = AnyGenre with { Genres = Genres.Rock };
    private static readonly VenueRules RockAndPop = AnyGenre with { Genres = Genres.Rock | Genres.Pop };

    // Os gêneros da música, se ela pode no bar de Rock e se pode no de Rock e Pop. Nos três primeiros casos ela tem um dos gêneros
    // dos dois bares; no último, não tem nenhum.
    [Theory]
    [InlineData(Genres.Rock, true, true)]
    [InlineData(Genres.Rock | Genres.Pop, true, true)]
    [InlineData(Genres.Rock | Genres.Samba, true, true)]
    [InlineData(Genres.Pop, false, true)]
    [InlineData(Genres.Pop | Genres.Samba, false, true)]
    [InlineData(Genres.Samba, false, false)]
    [InlineData(Genres.Samba | Genres.BluesJazz, false, false)]
    [InlineData(Genres.None, false, false)]
    public void Musica_do_catalogo_pode_em_bar_sem_genero_e_no_que_escolheu_um_dos_dela(Genres genres, bool inRock, bool inRockAndPop)
    {
        // A caixa "de qualquer gênero" é das músicas do YouTube: a do catálogo segue os gêneros dela com ou sem a caixa
        foreach (var ofAnyGenre in (bool[])[false, true])
        {
            ShouldBeAllowed(true, AnyGenre with { ExternalSongsOfAnyGenre = ofAnyGenre }, genres, isExternal: false);
            ShouldBeAllowed(inRock, Rock with { ExternalSongsOfAnyGenre = ofAnyGenre }, genres, isExternal: false);
            ShouldBeAllowed(inRockAndPop, RockAndPop with { ExternalSongsOfAnyGenre = ofAnyGenre }, genres, isExternal: false);
        }
    }

    // Os gêneros do bar, a caixa "de qualquer gênero" e se a música do YouTube, que nunca tem gênero, pode.
    [Theory]
    [InlineData(Genres.None, false, true)]
    [InlineData(Genres.None, true, true)]
    [InlineData(Genres.Rock, false, false)]
    [InlineData(Genres.Rock, true, true)]
    [InlineData(Genres.Rock | Genres.Pop, false, false)]
    [InlineData(Genres.Rock | Genres.Pop, true, true)]
    public void Musica_do_YouTube_so_pode_em_bar_com_genero_se_ele_aceita_as_de_qualquer_genero(Genres venue, bool ofAnyGenre, bool isAllowed) =>
        ShouldBeAllowed(isAllowed, AnyGenre with { Genres = venue, ExternalSongsOfAnyGenre = ofAnyGenre }, Genres.None, isExternal: true);

    // A versão karaokê segue a mesma linha da tabela com o karaokê ligado e, com ele desligado, não pode em bar nenhum.
    private static void ShouldBeAllowed(bool isAllowed, VenueRules rules, Genres genres, bool isExternal)
    {
        var (on, off) = (rules with { Karaoke = true }, rules with { Karaoke = false });
        var detail = $"música {(isExternal ? "de fora" : "do catálogo")} de \"{GenreList.Write(genres)}\" em {rules}";

        Allows(MediaKind.Clip, on).Should().Be(isAllowed, "clipe com karaokê: {0}", detail);
        Allows(MediaKind.Karaoke, on).Should().Be(isAllowed, "karaokê com karaokê: {0}", detail);
        Allows(MediaKind.Clip, off).Should().Be(isAllowed, "clipe sem karaokê: {0}", detail);
        Allows(MediaKind.Karaoke, off).Should().BeFalse("karaokê sem karaokê: {0}", detail);

        bool Allows(MediaKind kind, VenueRules venue) =>
            RequestRule.Allows(Songs.Known(Songs.Song("Evidências", "Banda Juker", kind), genres, isExternal), venue);
    }
}
