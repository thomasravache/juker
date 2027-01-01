using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

/// <summary>Os limites do que a equipe muda em Ajustes, com o texto de cada campo (SPEC-0040, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0040:UT-01")]
public sealed class VenueSettingsTests
{
    private const string SixtyLetters = "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij";

    private const string NameError = "Escreva o nome do bar, de 2 a 60 letras.";
    private const string ComandasError = "Use números de 1 a 99.999, o menor primeiro.";
    private const string MaxPendingError = "Use um número de 1 a 10.";
    private const string MaxMinutesError = "Use um número de 3 a 20.";
    private const string RepeatMinutesError = "Use um número de 0 a 240.";
    private const string UpToFiftyError = "Use um número de 0 a 50.";

    private static readonly VenueSettings Valid = new()
    {
        Name = "Bar do Rock",
        ComandaMin = 1,
        ComandaMax = 300,
        MaxPendingPerComanda = 3,
        MaxVideoMinutes = 10,
        RepeatMinutes = 60,
        VotesToRemove = 5,
        ExternalSearchesPerComanda = 5,
        Karaoke = true,
        Genres = Genres.None,
        ExternalSongsOfAnyGenre = false,
    };

    [Theory]
    [InlineData("Zé")]
    [InlineData("Bar do Zé & Cia")]
    [InlineData(SixtyLetters)]
    [InlineData("  Zé  ")]
    [InlineData("  " + SixtyLetters + "  ")]
    public void Nome_aceito_sem_contar_os_espacos_das_pontas(string name) => Accepted(Valid with { Name = name });

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData("Z")]
    [InlineData("  Z  ")]
    [InlineData(SixtyLetters + "a")]
    public void Nome_recusado(string name) => Refused(Valid with { Name = name }, nameof(VenueSettings.Name), NameError);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 99_999)]
    [InlineData(99_999, 99_999)]
    public void Comandas_aceitas(int min, int max) => Accepted(Valid with { ComandaMin = min, ComandaMax = max });

    // O erro da faixa é um só, na chave do primeiro campo, qualquer que seja o número errado.
    [Theory]
    [InlineData(0, 300)]
    [InlineData(-1, 300)]
    [InlineData(1, 100_000)]
    [InlineData(100_000, 100_000)]
    [InlineData(300, 1)]
    [InlineData(1, 0)]
    public void Comandas_recusadas(int min, int max) =>
        Refused(Valid with { ComandaMin = min, ComandaMax = max }, nameof(VenueSettings.ComandaMin), ComandasError);

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void Musicas_esperando_aceitas(int songs) => Accepted(Valid with { MaxPendingPerComanda = songs });

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Musicas_esperando_recusadas(int songs) =>
        Refused(Valid with { MaxPendingPerComanda = songs }, nameof(VenueSettings.MaxPendingPerComanda), MaxPendingError);

    [Theory]
    [InlineData(3)]
    [InlineData(20)]
    public void Duracao_aceita(int minutes) => Accepted(Valid with { MaxVideoMinutes = minutes });

    [Theory]
    [InlineData(2)]
    [InlineData(21)]
    public void Duracao_recusada(int minutes) =>
        Refused(Valid with { MaxVideoMinutes = minutes }, nameof(VenueSettings.MaxVideoMinutes), MaxMinutesError);

    [Theory]
    [InlineData(0)]
    [InlineData(240)]
    public void Espera_para_repetir_aceita(int minutes) => Accepted(Valid with { RepeatMinutes = minutes });

    [Theory]
    [InlineData(-1)]
    [InlineData(241)]
    public void Espera_para_repetir_recusada(int minutes) =>
        Refused(Valid with { RepeatMinutes = minutes }, nameof(VenueSettings.RepeatMinutes), RepeatMinutesError);

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    public void Votos_e_buscas_aceitos(int number)
    {
        Accepted(Valid with { VotesToRemove = number });
        Accepted(Valid with { ExternalSearchesPerComanda = number });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    public void Votos_e_buscas_recusados(int number)
    {
        Refused(Valid with { VotesToRemove = number }, nameof(VenueSettings.VotesToRemove), UpToFiftyError);
        Refused(Valid with { ExternalSearchesPerComanda = number }, nameof(VenueSettings.ExternalSearchesPerComanda), UpToFiftyError);
    }

    [Fact]
    public void Tudo_errado_de_uma_vez_traz_o_texto_de_cada_campo()
    {
        var errors = new VenueSettings
        {
            Name = "",
            ComandaMin = 300,
            ComandaMax = 1,
            MaxPendingPerComanda = 0,
            MaxVideoMinutes = 21,
            RepeatMinutes = 241,
            VotesToRemove = -1,
            ExternalSearchesPerComanda = 51,
            Karaoke = true,
            Genres = Genres.None,
            ExternalSongsOfAnyGenre = false,
        }.FindErrors();

        errors.ToDictionary(error => error.Key, error => string.Join('|', error.Value), StringComparer.Ordinal)
            .Should().BeEquivalentTo(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [nameof(VenueSettings.Name)] = NameError,
                [nameof(VenueSettings.ComandaMin)] = ComandasError,
                [nameof(VenueSettings.MaxPendingPerComanda)] = MaxPendingError,
                [nameof(VenueSettings.MaxVideoMinutes)] = MaxMinutesError,
                [nameof(VenueSettings.RepeatMinutes)] = RepeatMinutesError,
                [nameof(VenueSettings.VotesToRemove)] = UpToFiftyError,
                [nameof(VenueSettings.ExternalSearchesPerComanda)] = UpToFiftyError,
            });
    }

    private static void Accepted(VenueSettings settings) => settings.FindErrors().Should().BeEmpty();

    private static void Refused(VenueSettings settings, string field, string message)
    {
        var error = settings.FindErrors().Should().ContainSingle().Subject;
        error.Key.Should().Be(field);
        error.Value.Should().Equal(message);
    }
}
