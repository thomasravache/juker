using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.YouTube;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Cada linha da tabela "O que muda em cada música" (SPEC-0038, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class SongCheckTests
{
    // O código do vídeo de VideoJson.
    private const string Id = "abcDEF123_-";

    private static readonly DateTimeOffset Now = CheckSongs.Now;
    private static readonly CheckCount Nothing = new(Checked: 1, Left: 0, Returned: 0, Changed: 0);
    private static readonly CheckCount Changed = Nothing with { Changed = 1 };
    private static readonly CheckCount Left = Nothing with { Left = 1 };
    private static readonly CheckCount Returned = Nothing with { Returned = 1 };

    private static readonly CheckedSong Playing = CheckSongs.Song(Id);
    private static readonly ListedVideo Good = CheckSongs.Video(Id);
    private static readonly ListedVideo Renewed = Good with { Title = "Título Novo", Channel = "Canal Novo", Duration = TimeSpan.FromMinutes(5) };

    /// <summary>Um motivo de reprovação por linha: o campo da resposta e o valor dele.</summary>
    public static TheoryData<string, string> Refusals => new()
    {
        { "status.privacyStatus", "\"private\"" },
        { "status.embeddable", "false" },
        { "contentDetails.contentRating", """{ "ytRating": "ytAgeRestricted" }""" },
        { "contentDetails.regionRestriction", """{ "blocked": ["US", "BR"] }""" },
        { "status.madeForKids", "true" },
    };

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_que_tocava_e_passa_igual_continua_sem_entrar_em_conta() =>
        ShouldBecome(Playing, Good, Playing with { CheckedAt = Now }, Nothing);

    [Theory]
    [InlineData("Título Novo", "Canal", 240)]
    [InlineData("Música", "Canal Novo", 240)]
    [InlineData("Música", "Canal", 241)]
    [InlineData("Título Novo", "Canal Novo", 300)]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_que_tocava_e_passa_com_outro_dado_mudou_uma_vez_so(string title, string channel, int seconds)
    {
        var video = Good with { Title = title, Channel = channel, Duration = TimeSpan.FromSeconds(seconds) };

        ShouldBecome(Playing, video, With(Playing, video), Changed);
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_que_tocava_e_nao_passa_sai_com_os_dados_novos(string field, string value)
    {
        var video = Read(field, value);

        ShouldBecome(Playing, video, With(Playing, video) with { Available = false }, Left);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("\"P0D\"")]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Sem_duracao_sai_do_ar_com_a_duracao_que_tinha(string? duration)
    {
        var video = Read("contentDetails.duration", duration);
        var updated = With(Playing, video with { Duration = Playing.Duration }) with { Available = false };

        // O título e o canal novos valem do mesmo jeito, também para a que já estava fora
        ShouldBecome(Playing, video, updated, Left);
        ShouldBecome(Playing with { Available = false }, video, updated, Changed);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_que_tocava_e_nao_veio_sai_com_os_dados_que_tinha() =>
        ShouldBecome(Playing, video: null, Playing with { Available = false, CheckedAt = Now }, Left);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_fora_do_ar_com_menos_de_2_falhas_volta_com_os_dados_novos(int failures)
    {
        var song = Playing with { Available = false, TvFailures = failures };

        ShouldBecome(song, Good, song with { Available = true, CheckedAt = Now }, Returned);

        // Mesmo com outros dados, ela entra numa conta só
        ShouldBecome(song, Renewed, With(song, Renewed) with { Available = true }, Returned);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_fora_do_ar_com_2_ou_mais_falhas_continua_fora(int failures)
    {
        var song = Playing with { Available = false, TvFailures = failures };

        ShouldBecome(song, Good, song with { CheckedAt = Now }, Nothing);
        ShouldBecome(song, Renewed, With(song, Renewed), Changed);
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_fora_do_ar_que_nao_passa_continua_fora_com_os_dados_novos(string field, string value)
    {
        var song = Playing with { Available = false };
        var video = Read(field, value);
        ShouldBecome(song, video, With(song, video), Changed);

        // E, com os mesmos dados, não entra em conta nenhuma
        var same = With(song, video);
        ShouldBecome(same, video, same, Nothing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_fora_do_ar_que_nao_veio_continua_como_estava()
    {
        var song = Playing with { Available = false, TvFailures = 1 };

        ShouldBecome(song, video: null, song with { CheckedAt = Now }, Nothing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void A_duracao_maxima_do_bar_nao_conta()
    {
        var video = Good with { Duration = TimeSpan.FromMinutes(12) };

        ShouldBecome(With(Playing, video), video, With(Playing, video), Nothing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void O_grupo_soma_as_contas_e_o_video_que_ninguem_pediu_nao_aparece()
    {
        // Dado uma igual, uma que mudou, duas que saem, uma que volta e uma que continua fora, e a resposta em outra ordem
        CheckedSong[] songs =
        [
            CheckSongs.Song("igual"),
            CheckSongs.Song("mudou"),
            CheckSongs.Song("removida"),
            CheckSongs.Song("privada"),
            CheckSongs.Song("voltou") with { Available = false },
            CheckSongs.Song("falhou") with { Available = false, TvFailures = 2 },
        ];
        ListedVideo[] answer =
        [
            Renewed with { Id = "intruso" },
            CheckSongs.Video("falhou"),
            CheckSongs.Video("voltou"),
            CheckSongs.Video("privada") with { IsPrivate = true },
            Renewed with { Id = "mudou" },
            CheckSongs.Video("igual"),
        ];

        // Quando a regra roda
        var group = SongCheck.Apply(songs, answer, Now);

        // Então a conta é a soma, e só as pedidas voltam, todas conferidas agora
        group.Count.Should().Be(new CheckCount(Checked: 6, Left: 2, Returned: 1, Changed: 1));
        group.Songs.Should().OnlyContain(song => song.CheckedAt == Now);
        group.Songs.Select(song => (song.ExternalId, song.Available)).Should().BeEquivalentTo(
        [
            ("igual", true), ("mudou", true), ("removida", false), ("privada", false), ("voltou", true), ("falhou", false),
        ]);
        group.Songs.Where(song => string.Equals(song.Title, Renewed.Title, StringComparison.Ordinal))
            .Should().ContainSingle().Which.ExternalId.Should().Be("mudou");
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Video_repetido_na_resposta_conta_uma_vez_so()
    {
        var group = SongCheck.Apply([Playing], [Renewed, Renewed], Now);

        group.Songs.Should().ContainSingle().Which.Should().Be(With(Playing, Renewed));
        group.Count.Should().Be(Changed);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Letra_com_acentos_demais_e_cortada_em_200_e_nao_some()
    {
        // Dado um texto de 251 posições que é um símbolo só
        var text = "a" + new string('\u0301', 250);

        var song = SongCheck.Apply([Playing], [Good with { Title = text, Channel = text }], Now).Songs.Should().ContainSingle().Subject;

        (song.Title, song.Artist).Should().Be((text[..200], text[..200]));
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:UT-02")]
    public void Emoji_composto_comprido_e_cortado_sem_partir_nenhum_dos_que_o_formam()
    {
        // Dado um símbolo só, feito de emojis ligados, em que a posição 200 cai no meio de um deles
        var text = "👩\u0301" + string.Concat(Enumerable.Repeat("\u200d👩", 100));
        char.IsHighSurrogate(text[199]).Should().BeTrue();

        var song = SongCheck.Apply([Playing], [Good with { Title = text }], Now).Songs.Should().ContainSingle().Subject;

        song.Title.Should().BeOneOf(text[..199], text[..198]);
    }

    private static void ShouldBecome(CheckedSong song, ListedVideo? video, CheckedSong expected, CheckCount count)
    {
        var group = SongCheck.Apply([song], video is null ? [] : [video], Now);

        group.Songs.Should().ContainSingle().Which.Should().Be(expected);
        group.Count.Should().Be(count);
    }

    // A música com os dados deste vídeo, conferida agora. Ninguém corrigiu nada na planilha.
    private static CheckedSong With(CheckedSong song, ListedVideo video) => song with
    {
        Title = video.Title,
        Artist = video.Channel,
        Duration = video.Duration!.Value,
        CheckedAt = Now,
        LastTitle = video.Title,
        LastChannel = video.Channel,
    };

    // O vídeo reprovado vem com título, canal e duração novos, que também valem.
    private static ListedVideo Read(string field, string? value)
    {
        Action<JsonObject>[] changes =
        [
            VideoJson.Set("snippet.title", "\"Título Novo\""),
            VideoJson.Set("snippet.channelTitle", "\"Canal Novo\""),
            VideoJson.Set("contentDetails.duration", "\"PT5M\""),
            VideoJson.Set(field, value),
        ];
        return YouTubeVideos.Read(VideoJson.With(changes)).Should().ContainSingle().Subject;
    }
}
