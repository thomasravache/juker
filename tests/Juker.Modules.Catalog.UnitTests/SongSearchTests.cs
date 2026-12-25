using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SongSearchTests
{
    private const string Evidencias = "Evidências";
    private const string EvidenciasKaraoke = "Evidências (Karaokê)";
    private const string FioDeCabelo = "Fio de Cabelo";
    private const string BoateAzul = "Boate Azul";
    private const string BackInBlack = "Back In Black";
    private const string WeWillRockYou = "We Will Rock You";

    // Os exemplos da seção 6, fora da ordem alfabética: a ordem da resposta tem de vir da regra.
    private static readonly MediaItem[] Catalog =
    [
        Songs.Song(WeWillRockYou, "Queen"),
        Songs.Song("Tempo Perdido", "Legião Urbana"),
        Songs.Song(FioDeCabelo, "Chitãozinho & Xororó"),
        Songs.Song(EvidenciasKaraoke, "Canal do Karaokê", MediaKind.Karaoke),
        Songs.Song("Só Hoje", "Jota Quest"),
        Songs.Song(Evidencias, "Chitãozinho & Xororó"),
        Songs.Song("Grenade", "Bruno Mars"),
        Songs.Song("Don't Stop Believin'", "Journey"),
        Songs.Song(BoateAzul, "Bruno & Marrone"),
        Songs.Song(BackInBlack, "AC/DC"),
    ];

    [Theory]
    [InlineData("evidencias", Evidencias, EvidenciasKaraoke)]
    [InlineData("EVIDÊNCIAS!", Evidencias, EvidenciasKaraoke)]
    [InlineData("evidensias", Evidencias, EvidenciasKaraoke)]
    [InlineData("eviencias", Evidencias, EvidenciasKaraoke)]
    [InlineData("evidenncias", Evidencias, EvidenciasKaraoke)]
    [InlineData("evidnecias", Evidencias, EvidenciasKaraoke)]
    [InlineData("evidensia")]
    [InlineData("evi", Evidencias, EvidenciasKaraoke)]
    [InlineData("ev")]
    [InlineData("evidencias xororo", Evidencias, EvidenciasKaraoke, FioDeCabelo)]
    [InlineData("evidencias ze neto")]
    [InlineData("bruno marrone", BoateAzul, "Grenade")]
    [InlineData("acdc", BackInBlack)]
    [InlineData("ac dc", BackInBlack)]
    [InlineData("AC/DC", BackInBlack)]
    [InlineData("rcok", WeWillRockYou)]
    [InlineData("roc", WeWillRockYou)]
    [InlineData("rok")]
    [InlineData("so hoje", "Só Hoje")]
    [InlineData("dont stop", "Don't Stop Believin'")]
    [InlineData("tempo perdido legiao", "Tempo Perdido")]
    [InlineData("legiaourbana")]
    [InlineData("a")]
    [InlineData("!!")]
    [InlineData("%")]
    [InlineData("_")]
    [Trait("Spec", "SPEC-0015:UT-05")]
    public void Texto_da_tabela_acha_so_as_musicas_dela_na_ordem_dela(string text, params string[] expected) =>
        Titles(text).Should().Equal(expected);

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-05")]
    public void So_em_karaoke_deixa_de_fora_o_clipe() =>
        SongSearch.Find("evidencias", karaokeOnly: true, Catalog).Select(song => song.Title).Should().Equal(EvidenciasKaraoke);

    [Theory]
    [InlineData("queen queen", WeWillRockYou)]
    [InlineData("evidencias evidencias ze neto")]
    [InlineData("so ze")]
    [InlineData("evide\u0302ncias", Evidencias, EvidenciasKaraoke)]
    [Trait("Spec", "SPEC-0015:UT-05")]
    public void Palavra_repetida_conta_uma_metade_curta_nao_basta_e_acento_solto_nao_separa(string text, params string[] expected) =>
        Titles(text).Should().Equal(expected);

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-05")]
    public void So_os_oitenta_primeiros_caracteres_valem_sem_contar_os_espacos_das_pontas()
    {
        var spaces = new string(' ', 70);

        Titles($"evidencias{spaces}zzzzz yyyyy").Should().Equal(Evidencias, EvidenciasKaraoke);
        Titles($"{spaces}{spaces}evidencias{spaces}").Should().Equal(Evidencias, EvidenciasKaraoke);

        // Com as três palavras dentro dos 80, uma em três não basta
        Titles("evidencias zzzzz yyyyy").Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-05")]
    public void Palavra_igual_vem_antes_de_comeco_de_palavra_e_de_erro_e_depois_vale_a_ordem_alfabetica()
    {
        MediaItem[] songs =
        [
            Songs.Song("Zum Amor", "Um"),
            Songs.Song("Alto Amoroso", "Um"),
            Songs.Song("Bom Amog", "Um"),
            Songs.Song("Água de Amor", "Um"),
            Songs.Song("abraço de amor", "Um"),
            Songs.Song("Azul Amor", "Um"),
        ];

        SongSearch.Find("amor", karaokeOnly: false, songs).Select(song => song.Title).Should().Equal(
            "abraço de amor", "Água de Amor", "Azul Amor", "Zum Amor", "Alto Amoroso", "Bom Amog");
    }

    [Fact]
    [Trait("Spec", "SPEC-0015:UT-05")]
    public void Titulo_igual_desempata_por_artista_depois_tipo_depois_codigo_do_video()
    {
        MediaItem[] expected =
        [
            Songs.Song("Saudade", "ana", MediaKind.Other, "ddddddddddd"),
            Songs.Song("Saudade", "Ângela", MediaKind.Clip, "ccccccccccc"),
            Songs.Song("Saudade", "Bia", MediaKind.Clip, "bbbbbbbbbb1"),
            Songs.Song("Saudade", "Bia", MediaKind.Clip, "bbbbbbbbbb2"),
            Songs.Song("Saudade", "Bia", MediaKind.Karaoke, "aaaaaaaaaa1"),
            Songs.Song("Saudade", "Bia", MediaKind.Lyric, "aaaaaaaaaa0"),
        ];

        // Em qualquer ordem que o banco entregue
        SongSearch.Find("saudade", karaokeOnly: false, [.. expected.Reverse()]).Should().Equal(expected);
        SongSearch.Find("saudade", karaokeOnly: false, [.. expected.Skip(3), .. expected.Take(3)]).Should().Equal(expected);
    }

    [Theory]
    [InlineData("a", false)]
    [InlineData(" a ", false)]
    [InlineData("!!", false)]
    [InlineData("%", false)]
    [InlineData("_", false)]
    [InlineData("", false)]
    [InlineData("ev", true)]
    [InlineData("99", true)]
    [InlineData("wando", true)]
    [Trait("Spec", "SPEC-0015:UT-05")]
    public void So_vai_para_o_log_texto_de_dois_caracteres_ou_mais_com_alguma_palavra(string text, bool expected) =>
        SongSearch.HasWords(text).Should().Be(expected);

    private static IEnumerable<string> Titles(string text) =>
        SongSearch.Find(text, karaokeOnly: false, Catalog).Select(song => song.Title);
}
