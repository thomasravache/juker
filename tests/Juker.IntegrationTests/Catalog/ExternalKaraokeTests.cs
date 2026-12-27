using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A busca de karaokê fora do catálogo e o tipo que ela dá ao vídeo pedido (SPEC-0017, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalKaraokeTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0017:IT-03")]
    public async Task O_YouTube_recebe_a_palavra_karaoke_e_o_limite_soma_os_dois_modos()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var guest = await factory.GuestAsync(rock, 12);

        // Quando a comanda 12 busca "Evidências" no modo karaokê
        var found = await factory.FindOutsideAsync(rock, 12, "Evidências", karaoke: true);

        // Então o texto enviado tem a palavra, e o que ela digitou continua como estava
        youtube.Searches.Should().ContainSingle().Which["q"].Should().Be("Evidências karaokê");
        (found.Text, found.Karaoke, found.SearchesLeft).Should().Be(("Evidências", true, 4));
        var reopened = await factory.FindSearchAsync(guest, found.SearchId);
        reopened.Should().NotBeNull();
        (reopened.Text, reopened.Karaoke).Should().Be(("Evidências", true));
        reopened.Items.Should().Equal(found.Items).And.ContainSingle();

        // E o mesmo texto com a palavra já escrita usa o resultado guardado
        var written = await factory.FindOutsideAsync(rock, 12, "evidencias karaoke", karaoke: true);
        written.Items.Should().Equal(found.Items);
        (written.Karaoke, written.SearchesLeft).Should().Be((true, 4));
        youtube.Searches.Should().ContainSingle();

        // E, sem o modo, é outra busca, que gasta
        var plain = await factory.FindOutsideAsync(rock, 12, "Evidências");
        youtube.Searches.Select(search => search["q"]).Should().Equal("Evidências karaokê", "Evidências");
        plain.SearchId.Should().NotBe(found.SearchId);
        (plain.Text, plain.Karaoke, plain.SearchesLeft).Should().Be(("Evidências", false, 3));
        (await factory.FindSearchAsync(guest, plain.SearchId))!.Karaoke.Should().BeFalse();

        // Dado mais três textos, a 6ª é recusada nos dois modos, sem chamada
        await factory.FindOutsideAsync(rock, 12, "Boate Azul", karaoke: true);
        await factory.FindOutsideAsync(rock, 12, "Fio de Cabelo");
        await factory.FindOutsideAsync(rock, 12, "Tempo Perdido", karaoke: true);
        foreach (var isKaraoke in new[] { true, false })
        {
            (await factory.SearchOutsideAsync(rock, 12, "Pense em Mim", isKaraoke)).Error.Should().Be(ExternalShortcuts.LimitReached("as 5 buscas"));

            // E o que já foi buscado em cada modo ainda responde
            (await factory.FindOutsideAsync(rock, 12, "EVIDÊNCIAS", isKaraoke)).SearchesLeft.Should().Be(0);
        }

        youtube.Searches.Should().HaveCount(5);

        // E a comanda 7 ainda busca
        (await factory.FindOutsideAsync(rock, 7, "Pense em Mim", karaoke: true)).SearchesLeft.Should().Be(4);
        youtube.Searches.Should().HaveCount(6);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-03")]
    public async Task O_resultado_guardado_e_separado_por_modo_mesmo_quando_o_texto_enviado_e_igual()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Dado quem digitou "Evidências karaokê" sem ligar o modo, e quem ligou e digitou só o nome
        var plain = await factory.FindOutsideAsync(rock, 12, "Evidências karaokê");
        var karaoke = await factory.FindOutsideAsync(rock, 12, "Evidências", karaoke: true);

        // Então são duas buscas, cada uma do seu modo
        youtube.Searches.Select(search => search["q"]).Should().Equal("Evidências karaokê", "Evidências karaokê");
        karaoke.SearchId.Should().NotBe(plain.SearchId);
        (plain.Karaoke, karaoke.Karaoke).Should().Be((false, true));

        // E outra comanda usa o guardado de cada modo sem gastar
        foreach (var isKaraoke in new[] { true, false })
        {
            var saved = await factory.FindOutsideAsync(rock, 7, "evidencias KARAOKE!", isKaraoke);
            (saved.Karaoke, saved.SearchesLeft).Should().Be((isKaraoke, 5));
        }

        youtube.Searches.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-03")]
    public async Task A_palavra_entra_depois_do_corte_em_80_e_nao_se_perde_na_hora_de_guardar()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var eighty = string.Concat(Enumerable.Repeat("dez letra.", 8));

        // Quando o texto passa de 80, também com a palavra só na parte cortada
        var plain = await factory.FindOutsideAsync(rock, 12, eighty);
        var karaoke = await factory.FindOutsideAsync(rock, 12, $"{eighty} e o resto karaokê", karaoke: true);

        // Então vão os 80 primeiros e a palavra, numa busca separada da normal
        youtube.Searches.Select(search => search["q"]).Should().Equal(eighty, $"{eighty} karaokê");
        (karaoke.Text, karaoke.Karaoke, karaoke.SearchesLeft).Should().Be((eighty, true, 3));
        karaoke.Items.Should().ContainSingle().And.NotEqual(plain.Items);

        // E o mesmo texto de novo não gasta em nenhum dos dois modos
        (await factory.FindOutsideAsync(rock, 12, eighty, karaoke: true)).Items.Should().Equal(karaoke.Items);
        (await factory.FindOutsideAsync(rock, 12, eighty)).Items.Should().Equal(plain.Items);
        youtube.Searches.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-03")]
    public async Task Texto_curto_nao_vira_busca_por_ganhar_a_palavra_e_o_caractere_nulo_conta_como_espaco()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Menos de 2 caracteres que contam não sai do servidor, como na busca normal
        foreach (var text in new[] { "", "   ", "a", " é ", "a!", "?!..." })
        {
            var nothing = await factory.FindOutsideAsync(rock, 12, text, karaoke: true);

            nothing.SearchId.Should().BeEmpty("{0} não tem o que buscar", text);
            nothing.Items.Should().BeEmpty();
            (nothing.Text, nothing.Karaoke, nothing.SearchesLeft).Should().Be((text.Trim(), true, 5));
        }

        youtube.Operations.Should().BeEmpty();

        // E o caractere nulo, que o Postgres não guarda, vira espaço antes de a palavra ser procurada
        var broken = await factory.FindOutsideAsync(rock, 12, "\0Evidências\0", karaoke: true);
        broken.Text.Should().Be("Evidências");
        await factory.FindOutsideAsync(rock, 12, "Boate\0karaokê\0azul", karaoke: true);
        youtube.Searches.Select(search => search["q"]).Should().Equal("Evidências karaokê", "Boate karaokê azul");
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task So_muda_de_tipo_o_video_de_fora_que_a_propria_comanda_achou_cantando()
    {
        // Dado um clipe e um "outro" importados, que a busca de karaokê da comanda 12 também acha
        var first = new FakeVideo("cantar00001", "Evidências para cantar");
        var second = new FakeVideo("cantar00002", "Evidências playback");
        var plain = new FakeVideo("normal00001", "Boate Azul de Fora");
        var clip = new FakeVideo("importado01", "Evidências ao vivo de fora");
        var other = new FakeVideo("importado02", "Evidências ensaio de fora");
        using var youtube = new ScriptedYouTube()
            .Finds("Evidências karaokê", first, second, clip, other)
            .Finds("Boate Azul", plain, second);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await factory.ImportAsync(CatalogShortcuts.Sheet($"Evidências;Banda;clipe;{clip.Id};3:25;", $"Ensaio;Banda;outro;{other.Id};3:25;"));
        var twelve = await factory.GuestAsync(rock, 12);
        var seven = await factory.GuestAsync(rock, 7);
        var found = await factory.FindOutsideAsync(rock, 12, "Evidências", karaoke: true);
        found.Items.Select(item => item.Kind).Should().Equal(MediaKind.Other, MediaKind.Other, MediaKind.Clip, MediaKind.Other);
        var normal = await factory.FindOutsideAsync(rock, 12, "Boate Azul");
        await factory.FindOutsideAsync(rock, 7, "Boate Azul");
        var wanted = found.Items[1].MediaId;

        // Quando a comanda 7, que só o achou numa busca normal, e a 12 de outro bar marcam o segundo (AB-02)
        await factory.MarkKaraokeAsync(seven, wanted);
        await factory.MarkKaraokeAsync(await factory.GuestAsync(samba, 12), wanted);

        // E a 12 marca o que achou na busca normal, os dois importados e uma música que não existe
        await factory.MarkKaraokeAsync(twelve, normal.Items[0].MediaId);
        await factory.MarkKaraokeAsync(twelve, found.Items[2].MediaId);
        await factory.MarkKaraokeAsync(twelve, found.Items[3].MediaId);
        await factory.MarkKaraokeAsync(twelve, Guid.NewGuid());

        // Então nenhum muda de tipo
        (await KindOfAsync(normal.Items[0].MediaId)).Should().Be(MediaKind.Other);
        foreach (var item in found.Items)
        {
            (await KindOfAsync(item.MediaId)).Should().Be(item.Kind, "{0} fica como estava", item.Title);
        }

        // E a 12, de outro aparelho dela, muda só o segundo
        await factory.MarkKaraokeAsync(await factory.GuestAsync(rock, 12), wanted);
        (await KindOfAsync(wanted)).Should().Be(MediaKind.Karaoke);
        (await KindOfAsync(found.Items[0].MediaId)).Should().Be(MediaKind.Other);
        (await factory.FindSearchAsync(twelve, found.SearchId))!.Items.Select(item => item.Kind)
            .Should().Equal(MediaKind.Other, MediaKind.Karaoke, MediaKind.Clip, MediaKind.Other);

        // Marcar de novo não é erro, e a música continua fora do catálogo do bar
        await factory.MarkKaraokeAsync(twelve, wanted);
        (await KindOfAsync(wanted)).Should().Be(MediaKind.Karaoke);
        (await factory.SearchAsync(rock, "evidencias", karaokeOnly: true)).Should().BeEmpty();

        // E, na noite seguinte, a busca da noite passada não vale mais
        factory.Time.Advance(TimeSpan.FromDays(1));
        await factory.MarkKaraokeAsync(await factory.GuestAsync(rock, 12), found.Items[0].MediaId);
        (await KindOfAsync(found.Items[0].MediaId)).Should().Be(MediaKind.Other);

        async Task<MediaKind> KindOfAsync(Guid mediaId) => (await factory.FindSongAsync(rock, mediaId))!.Kind;
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task Consulta_nova_ao_YouTube_nao_desfaz_a_marca()
    {
        var song = new FakeVideo("cantar00001", "Evidências para cantar");
        using var youtube = new ScriptedYouTube().Finds("Evidências karaokê", song).Finds("Evidências", song);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var found = await factory.FindOutsideAsync(rock, 12, "Evidências", karaoke: true);
        await factory.MarkKaraokeAsync(await factory.GuestAsync(rock, 12), found.Items[0].MediaId);

        // Quando uma busca normal o traz e, 8 dias depois, a de karaokê é feita de novo
        var plain = await factory.FindOutsideAsync(rock, 7, "Evidências");
        factory.Time.Advance(TimeSpan.FromDays(8));
        var renewed = await factory.FindOutsideAsync(rock, 7, "Evidências", karaoke: true);

        // Então saíram três chamadas, e o tipo é o que a comanda 12 escolheu
        youtube.Searches.Should().HaveCount(3);
        foreach (var results in new[] { plain, renewed })
        {
            results.Items.Should().ContainSingle().Which.Should().Match<MediaItem>(item =>
                item.MediaId == found.Items[0].MediaId && item.Kind == MediaKind.Karaoke);
        }
    }
}
