using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O que a página Ajustes deixa no log de operação: o bar e quem fez, sem nada do que foi digitado (SPEC-0040, seção 8).</summary>
[Trait("Category", "Integration")]
public sealed class SettingsLogTests(PostgresFixture db)
{
    // Uma palavra que não aparece por acaso em outra linha do log.
    private const string TypedName = "Zirigumtum";

    private static readonly string[] AllFields =
    [
        nameof(VenueSettings.Name), nameof(VenueSettings.ComandaMin), nameof(VenueSettings.ComandaMax),
        nameof(VenueSettings.MaxPendingPerComanda), nameof(VenueSettings.MaxVideoMinutes), nameof(VenueSettings.RepeatMinutes),
        nameof(VenueSettings.VotesToRemove), nameof(VenueSettings.ExternalSearchesPerComanda), nameof(VenueSettings.Karaoke),
        nameof(VenueSettings.Genres), nameof(VenueSettings.ExternalSongsOfAnyGenre),
    ];

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-02")]
    public async Task Cada_ajuste_salvo_deixa_uma_linha_so_com_os_nomes_dos_campos_que_mudaram()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await OpenAsync(logs);
        var staff = await SignInAnaAsync(site);
        using var ana = await site.EnterAsync();

        // Quando a página recusa, então não há linha: nada foi salvo
        var start = logs.Records.Count;
        (await ana.SaveAsync(("nome", TypedName), ("porComanda", 11))).Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        LinesBy(staff, logs, start).Should().BeEmpty();

        // Quando três campos mudam, então a linha diz quais, sem o valor antigo nem o novo
        (await ana.SaveAsync(("nome", TypedName), ("comandaAte", 217), ("porComanda", 7))).ShouldBeSaved();
        var changed = LinesBy(staff, logs, start).Should().ContainSingle().Subject;
        FieldsIn(changed).Should().Equal(
            nameof(VenueSettings.Name), nameof(VenueSettings.ComandaMax), nameof(VenueSettings.MaxPendingPerComanda));
        WithoutIds(changed, staff).Should().NotMatchRegex("[0-9]", "nenhum número digitado vai para o log");

        // Quando ela salva de novo sem mudar nada, então a linha não diz campo nenhum
        start = logs.Records.Count;
        (await ana.SaveAsync(("nome", TypedName), ("comandaAte", 217), ("porComanda", 7))).ShouldBeSaved();
        FieldsIn(LinesBy(staff, logs, start).Should().ContainSingle().Subject).Should().BeEmpty();

        // Quando os outros cinco mudam, então são eles que aparecem
        start = logs.Records.Count;
        (await ana.SaveAsync(
            ("nome", TypedName), ("comandaDe", 2), ("comandaAte", 217), ("porComanda", 7), ("minutosMusica", 11), ("minutosRepetir", 61),
            ("votosTirar", 6), ("buscas", 6))).ShouldBeSaved();
        FieldsIn(LinesBy(staff, logs, start).Should().ContainSingle().Subject).Should().Equal(
            nameof(VenueSettings.ComandaMin),
            nameof(VenueSettings.MaxVideoMinutes),
            nameof(VenueSettings.RepeatMinutes),
            nameof(VenueSettings.VotesToRemove),
            nameof(VenueSettings.ExternalSearchesPerComanda));

        // E o nome digitado não está em registro nenhum, de categoria nenhuma
        logs.Records.Should().Contain(record => record.Level == LogLevel.Debug, "o log guarda todos os níveis");
        logs.Records.Where(record => record.FullText.Contains(TypedName, StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-01")]
    public async Task Karaoke_desligado_deixa_uma_linha_so_com_o_nome_do_campo()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await OpenAsync(logs);
        var staff = await SignInAnaAsync(site);
        using var ana = await site.EnterAsync();
        var start = logs.Records.Count;

        (await ana.SendAsync(SettingsSteps.Address, SettingsSteps.WithoutKaraoke(await ana.OpenSettingsAsync()))).ShouldBeSaved();

        FieldsIn(LinesBy(staff, logs, start).Should().ContainSingle().Subject).Should().Equal(nameof(VenueSettings.Karaoke));
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-04")]
    public async Task Generos_mudados_deixam_uma_linha_so_com_o_nome_do_campo()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await OpenAsync(logs);
        var staff = await SignInAnaAsync(site);
        using var ana = await site.EnterAsync();
        var start = logs.Records.Count;

        // Quando ela marca um gênero, então a linha diz o campo, e não qual gênero
        (await ana.SaveFromAsync(await ana.OpenSettingsAsync(), (SettingsSteps.Genre, "sertanejo"))).ShouldBeSaved();
        var chosen = LinesBy(staff, logs, start).Should().ContainSingle().Subject;
        FieldsIn(chosen).Should().Equal(nameof(VenueSettings.Genres));
        chosen.Should().NotContainEquivalentOf("sertanejo");

        // E a caixa do YouTube é outro campo
        start = logs.Records.Count;
        (await ana.SaveFromAsync(await ana.OpenSettingsAsync(), (SettingsSteps.AnyGenre, 1))).ShouldBeSaved();
        FieldsIn(LinesBy(staff, logs, start).Should().ContainSingle().Subject).Should().Equal(nameof(VenueSettings.ExternalSongsOfAnyGenre));
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task Senha_trocada_deixa_uma_linha_e_a_recusada_nenhuma()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await OpenAsync(logs);
        var staff = await SignInAnaAsync(site);
        using var ana = await site.EnterAsync();
        var start = logs.Records.Count;

        (await ana.SendAsync(SettingsSteps.ChangePassword, ("atual", SettingsSteps.WrongPassword))).Status
            .Should().Be(HttpStatusCode.UnprocessableEntity);
        LinesBy(staff, logs, start).Should().BeEmpty();

        // As senhas, em qualquer registro, quem confere é o SettingsPasswordTests
        (await ana.SendAsync(SettingsSteps.ChangePassword, ("atual", site.Password))).ShouldShowNewPassword();
        LinesBy(staff, logs, start).Should().HaveCount(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-06")]
    public async Task TV_desconectada_deixa_uma_linha()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await OpenAsync(logs);
        var staff = await SignInAnaAsync(site);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        using var ana = await site.EnterAsync();
        var start = logs.Records.Count;

        (await ana.SendAsync(SettingsSteps.Disconnect)).ShouldGoTo($"{SettingsSteps.Address}?feito=tv");

        LinesBy(staff, logs, start).Should().HaveCount(1);
    }

    private Task<AdminSite> OpenAsync(RecordingLoggerProvider logs) =>
        AdminSite.OpenAsync(db, factory => factory.ConfigureServices(services => services.RecordEverything(logs)));

    private static async Task<StaffIdentity> SignInAnaAsync(AdminSite site) =>
        (await site.Factory.OpenSessionAsync(AdminSite.UserName, site.Password)).Staff;

    // As linhas do Juker, a partir desta posição, que dizem quem fez. Todas têm de dizer também em que bar.
    private static List<string> LinesBy(StaffIdentity staff, RecordingLoggerProvider logs, int start)
    {
        var lines = logs.Records.Skip(start)
            .Where(record => record.Category.StartsWith("Juker.", StringComparison.Ordinal))
            .Where(record => record.Message.Contains($"{staff.StaffId}", StringComparison.OrdinalIgnoreCase))
            .ToList();
        lines.Should().OnlyContain(record => record.Level == LogLevel.Information);
        lines.Should().OnlyContain(record => record.Message.Contains($"{staff.Venue.Value}", StringComparison.OrdinalIgnoreCase));
        return [.. lines.Select(record => record.Message)];
    }

    private static IEnumerable<string> FieldsIn(string line) => AllFields.Where(field => line.Contains(field, StringComparison.Ordinal));

    private static string WithoutIds(string line, StaffIdentity staff) => line
        .Replace($"{staff.StaffId}", "", StringComparison.OrdinalIgnoreCase)
        .Replace($"{staff.Venue.Value}", "", StringComparison.OrdinalIgnoreCase);
}
