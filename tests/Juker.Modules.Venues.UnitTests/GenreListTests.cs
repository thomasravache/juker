using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

/// <summary>Os 14 gêneros, com o número, o texto e o nome de cada um, e a leitura do texto deles (SPEC-0056, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0056:UT-01")]
public sealed class GenreListTests
{
    private const string AllSlugs = "rock,pop,sertanejo,samba,mpb,forro,funk,rap,eletronica,reggae,axe,brega,gospel,blues-jazz";

    // A tabela do contrato, escrita à mão: os números ficam no banco e os textos, nas planilhas. Nenhum deles pode mudar.
    private static readonly (Genres Genre, int Number, string Slug, string Name)[] Table =
    [
        (Genres.Rock, 1, "rock", "Rock"),
        (Genres.Pop, 2, "pop", "Pop"),
        (Genres.Sertanejo, 4, "sertanejo", "Sertanejo"),
        (Genres.Samba, 8, "samba", "Samba e pagode"),
        (Genres.Mpb, 16, "mpb", "MPB"),
        (Genres.Forro, 32, "forro", "Forró e piseiro"),
        (Genres.Funk, 64, "funk", "Funk"),
        (Genres.Rap, 128, "rap", "Rap e trap"),
        (Genres.Electronic, 256, "eletronica", "Eletrônica"),
        (Genres.Reggae, 512, "reggae", "Reggae"),
        (Genres.Axe, 1024, "axe", "Axé"),
        (Genres.Brega, 2048, "brega", "Brega e arrocha"),
        (Genres.Gospel, 4096, "gospel", "Gospel"),
        (Genres.BluesJazz, 8192, "blues-jazz", "Blues e jazz"),
    ];

    [Fact]
    public void Os_14_generos_tem_o_numero_o_texto_e_o_nome_do_contrato_na_ordem_da_tabela()
    {
        // O enum tem estes 14 e o "sem gênero", que é o zero
        Enum.GetValues<Genres>().Should().Equal([Genres.None, .. Table.Select(row => row.Genre)]);
        Table.Should().AllSatisfy(row => ((int)row.Genre).Should().Be(row.Number, "é o número de {0} no banco", row.Slug));
        ((int)Genres.None).Should().Be(0);

        // E a lista que as telas e os comandos usam tem os mesmos, na mesma ordem
        GenreList.All.Should().Equal(Table.Select(row => new GenreName(row.Genre, row.Slug, row.Name)));
    }

    [Fact]
    public void Cada_genero_sai_com_o_texto_da_planilha_e_lido_de_volta_e_ele_mesmo() =>
        Table.Should().AllSatisfy(row =>
        {
            GenreList.Write(row.Genre).Should().Be(row.Slug);
            GenreList.Read(row.Slug).Should().Be(row.Genre);
            GenreList.Read(GenreList.Write(row.Genre)).Should().Be(row.Genre);
        });

    // Os quatro primeiros são os da seção 6.1. No forró com \u0301, o acento é um caractere separado da letra.
    [Theory]
    [InlineData("rock", Genres.Rock)]
    [InlineData(" Rock , POP ", Genres.Rock | Genres.Pop)]
    [InlineData("forró", Genres.Forro)]
    [InlineData("axé,axe", Genres.Axe)]
    [InlineData("forro\u0301", Genres.Forro)]
    [InlineData("ELETRÔNICA", Genres.Electronic)]
    [InlineData("Blues-Jazz,MPB,samba,mpb", Genres.Samba | Genres.Mpb | Genres.BluesJazz)]
    [InlineData(AllSlugs, (Genres)16_383)]
    public void Leitura_ignora_acento_maiuscula_repeticao_ordem_e_espaco_nas_pontas(string text, Genres expected) =>
        GenreList.Read(text).Should().Be(expected);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Texto_vazio_e_sem_genero_e_nao_erro(string text) => GenreList.Read(text).Should().Be(Genres.None);

    // Os três primeiros são os da seção 6.1. Só vale o texto da planilha: não o nome da tela, nem o do enum, nem o número dele.
    [Theory]
    [InlineData("roque")]
    [InlineData("rock,roque")]
    [InlineData("samba e pagode")]
    [InlineData("roque,rock")]
    [InlineData("rock pop")]
    [InlineData("blues jazz")]
    [InlineData("bluesjazz")]
    [InlineData("electronic")]
    [InlineData("none")]
    [InlineData("1")]
    public void Um_genero_desconhecido_recusa_o_texto_inteiro(string text) => GenreList.Read(text).Should().BeNull();

    [Fact]
    public void Varios_generos_saem_separados_por_virgula_na_ordem_da_tabela()
    {
        GenreList.Write(Genres.Pop | Genres.Rock).Should().Be("rock,pop");
        GenreList.Write(Genres.BluesJazz | Genres.Forro | Genres.Pop).Should().Be("pop,forro,blues-jazz");
        GenreList.Write((Genres)16_383).Should().Be(AllSlugs);
    }
}
