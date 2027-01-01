using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.SharedKernel;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0011:UT-01")]
public sealed class OptionLimitsTests
{
    private const string FortyLetters = "abcdefghijabcdefghijabcdefghijabcdefghij";
    private const string SixtyLetters = FortyLetters + "abcdefghijabcdefghij";

    private const string SlugError = "Slug inválido: use de 3 a 40 letras minúsculas sem acento, números ou hífen.";
    private const string NameError = "Nome inválido: use de 2 a 60 letras.";
    private const string ComandasError = "Comandas inválidas: use mínimo-máximo, de 1 a 99999, como 1-300.";
    private const string MaxPendingError = "--max-pending vai de 1 a 10.";
    private const string MaxMinutesError = "--max-minutes vai de 3 a 20.";
    private const string RepeatMinutesError = "--repeat-minutes vai de 0 a 240.";
    private const string NightCutoffError = "--night-cutoff vai de 00:00 a 11:59, como 06:00.";
    private const string ExternalSearchesError = "--external-searches vai de 0 a 50.";
    private const string KaraokeError = "--karaoke aceita sim ou nao.";
    private const string GenresError =
        "--genres aceita todos ou rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel e blues-jazz.";
    private const string ExternalAnyGenreError = "--external-any-genre aceita sim ou nao.";
    private const string UserNameError =
        "Usuário inválido: use de 3 a 40 letras minúsculas sem acento, números, ponto ou hífen.";

    [Theory]
    [InlineData("abc")]
    [InlineData("bar-2")]
    [InlineData(FortyLetters)]
    public void Slug_aceito(string text) => Accepted(OptionLimits.Slug(text), text);

    // Os dois últimos: quebra de linha no fim e algarismo de outro alfabeto, que uma expressão regular descuidada aceita.
    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData(FortyLetters + "a")]
    [InlineData("Rock")]
    [InlineData("são")]
    [InlineData("bar_2")]
    [InlineData("rock\n")]
    [InlineData("bar\u0663")]
    public void Slug_recusado(string text) => Refused(OptionLimits.Slug(text), SlugError);

    [Theory]
    [InlineData("ana")]
    [InlineData("ana.paula")]
    [InlineData("beto-2")]
    [InlineData(FortyLetters)]
    public void Usuario_aceito(string text) => Accepted(OptionLimits.UserName(text), text);

    [Theory]
    [InlineData("")]
    [InlineData("an")]
    [InlineData(FortyLetters + "a")]
    [InlineData("Ana")]
    [InlineData("joão")]
    [InlineData("ana_p")]
    [InlineData("ana@bar")]
    [InlineData("ana\n")]
    [InlineData("ana\u0663")]
    public void Usuario_recusado(string text) => Refused(OptionLimits.UserName(text), UserNameError);

    [Theory]
    [InlineData("Zé", "Zé")]
    [InlineData("Bar do Rock", "Bar do Rock")]
    [InlineData(SixtyLetters, SixtyLetters)]
    [InlineData("  Zé  ", "Zé")]
    [InlineData("  " + SixtyLetters + "  ", SixtyLetters)]
    public void Nome_aceito_sem_contar_os_espacos_das_pontas(string text, string name) => Accepted(OptionLimits.Name(text), name);

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData("Z")]
    [InlineData("  Z  ")]
    [InlineData(SixtyLetters + "a")]
    public void Nome_recusado(string text) => Refused(OptionLimits.Name(text), NameError);

    [Theory]
    [InlineData("1-1", 1, 1)]
    [InlineData("1-300", 1, 300)]
    [InlineData("1-99999", 1, 99_999)]
    public void Comandas_aceitas(string text, int min, int max) => Accepted(OptionLimits.Comandas(text), new ComandaRange(min, max));

    [Theory]
    [InlineData("")]
    [InlineData("0-300")]
    [InlineData("300-1")]
    [InlineData("1-100000")]
    [InlineData("1-99999999999")]
    [InlineData("300")]
    [InlineData("um-dez")]
    public void Comandas_recusadas(string text) => Refused(OptionLimits.Comandas(text), ComandasError);

    [Theory]
    [InlineData("1", 1)]
    [InlineData("10", 10)]
    public void Musicas_esperando_aceitas(string text, int songs) => Accepted(OptionLimits.MaxPending(text), songs);

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("11")]
    [InlineData("dez")]
    [InlineData("99999999999")]
    public void Musicas_esperando_recusadas(string text) => Refused(OptionLimits.MaxPending(text), MaxPendingError);

    [Theory]
    [InlineData("3", 3)]
    [InlineData("20", 20)]
    public void Duracao_do_video_aceita(string text, int minutes) =>
        Accepted(OptionLimits.MaxMinutes(text), TimeSpan.FromMinutes(minutes));

    [Theory]
    [InlineData("2")]
    [InlineData("21")]
    [InlineData("dez")]
    public void Duracao_do_video_recusada(string text) => Refused(OptionLimits.MaxMinutes(text), MaxMinutesError);

    [Theory]
    [InlineData("0", 0)]
    [InlineData("240", 240)]
    public void Espera_para_repetir_aceita(string text, int minutes) =>
        Accepted(OptionLimits.RepeatMinutes(text), TimeSpan.FromMinutes(minutes));

    [Theory]
    [InlineData("-1")]
    [InlineData("241")]
    [InlineData("dez")]
    public void Espera_para_repetir_recusada(string text) => Refused(OptionLimits.RepeatMinutes(text), RepeatMinutesError);

    [Theory]
    [InlineData("00:00")]
    [InlineData("06:00")]
    [InlineData("11:59")]
    public void Virada_da_noite_aceita(string text) =>
        Accepted(OptionLimits.NightCutoff(text), TimeOnly.ParseExact(text, "HH:mm", CultureInfo.InvariantCulture));

    [Theory]
    [InlineData("")]
    [InlineData("12:00")]
    [InlineData("6:00")]
    [InlineData("24:00")]
    [InlineData("seis")]
    public void Virada_da_noite_recusada(string text) => Refused(OptionLimits.NightCutoff(text), NightCutoffError);

    [Theory]
    [InlineData("0", 0)]
    [InlineData("5", 5)]
    [InlineData("50", 50)]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public void Buscas_no_YouTube_aceitas(string text, int searches) => Accepted(OptionLimits.ExternalSearches(text), searches);

    [Theory]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("51")]
    [InlineData("cinco")]
    [InlineData("99999999999")]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public void Buscas_no_YouTube_recusadas(string text) => Refused(OptionLimits.ExternalSearches(text), ExternalSearchesError);

    [Theory]
    [InlineData("sim", true)]
    [InlineData("SIM", true)]
    [InlineData("nao", false)]
    [InlineData("não", false)]
    [Trait("Spec", "SPEC-0055:UT-02")]
    public void Karaoke_aceito(string text, bool karaoke) => Accepted(OptionLimits.Karaoke(text), karaoke);

    [Theory]
    [InlineData("")]
    [InlineData("talvez")]
    [Trait("Spec", "SPEC-0055:UT-02")]
    public void Karaoke_recusado(string text) => Refused(OptionLimits.Karaoke(text), KaraokeError);

    // Os gêneros são lidos como na planilha: sem ligar para acento, maiúscula, ordem e espaço nas pontas.
    [Theory]
    [InlineData("rock,blues-jazz", Genres.Rock | Genres.BluesJazz)]
    [InlineData(" Blues-Jazz , ROCK ", Genres.Rock | Genres.BluesJazz)]
    [InlineData("forró", Genres.Forro)]
    [InlineData("todos", Genres.None)]
    [Trait("Spec", "SPEC-0057:UT-03")]
    public void Generos_aceitos(string text, Genres genres) => Accepted(OptionLimits.Genres(text), genres);

    // Na planilha, a célula vazia é "sem gênero". Aqui ela é engano: quem quer tocar de tudo escreve "todos", e sozinho.
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("roque")]
    [InlineData("rock,roque")]
    [InlineData("todos,rock")]
    [Trait("Spec", "SPEC-0057:UT-03")]
    public void Generos_recusados(string text) => Refused(OptionLimits.Genres(text), GenresError);

    [Theory]
    [InlineData("sim", true)]
    [InlineData("nao", false)]
    [Trait("Spec", "SPEC-0057:UT-03")]
    public void Musicas_do_YouTube_de_qualquer_genero_aceitas(string text, bool ofAnyGenre) =>
        Accepted(OptionLimits.ExternalAnyGenre(text), ofAnyGenre);

    [Theory]
    [InlineData("")]
    [InlineData("talvez")]
    [Trait("Spec", "SPEC-0057:UT-03")]
    public void Musicas_do_YouTube_de_qualquer_genero_recusadas(string text) =>
        Refused(OptionLimits.ExternalAnyGenre(text), ExternalAnyGenreError);

    private static void Accepted<T>(Result<T> result, T value)
    {
        result.Error.Should().BeNull();
        result.Value.Should().Be(value);
    }

    private static void Refused(Result result, string message)
    {
        result.IsFailure.Should().BeTrue();
        result.Error!.Message.Should().Be(message);
    }
}
