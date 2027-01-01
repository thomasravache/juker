using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>Os ajustes da equipe e o comando <c>venue</c> decidem igual (SPEC-0040, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VenueSettingsTests(PostgresFixture db)
{
    private const string SixtyLetters = "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij";
    private const string NameError = "Escreva o nome do bar, de 2 a 60 letras.";
    private const string ComandasError = "Use números de 1 a 99.999, o menor primeiro.";

    // Cada linha: a opção do comando com o valor, a mesma mudança pela página e, se é recusada, o campo e o texto dele.
    private static readonly (string Option, string Text, Func<VenueSettings, VenueSettings> Change, string? Field, string? Error)[] Cases =
    [
        ("--name", "Zé", settings => settings with { Name = "Zé" }, null, null),
        ("--name", $"  {SixtyLetters}  ", settings => settings with { Name = $"  {SixtyLetters}  " }, null, null),
        ("--name", "Z", settings => settings with { Name = "Z" }, nameof(VenueSettings.Name), NameError),
        ("--name", "    ", settings => settings with { Name = "    " }, nameof(VenueSettings.Name), NameError),
        ("--name", $"{SixtyLetters}a", settings => settings with { Name = $"{SixtyLetters}a" }, nameof(VenueSettings.Name), NameError),
        ("--comandas", "1-99999", settings => settings with { ComandaMin = 1, ComandaMax = 99_999 }, null, null),
        ("--comandas", "10-10", settings => settings with { ComandaMin = 10, ComandaMax = 10 }, null, null),
        ("--comandas", "0-300", settings => settings with { ComandaMin = 0, ComandaMax = 300 }, nameof(VenueSettings.ComandaMin), ComandasError),
        ("--comandas", "1-100000", settings => settings with { ComandaMin = 1, ComandaMax = 100_000 }, nameof(VenueSettings.ComandaMin), ComandasError),
        ("--comandas", "300-1", settings => settings with { ComandaMin = 300, ComandaMax = 1 }, nameof(VenueSettings.ComandaMin), ComandasError),
        .. Range("--max-pending", nameof(VenueSettings.MaxPendingPerComanda), 1, 10, (settings, number) => settings with { MaxPendingPerComanda = number }),
        .. Range("--max-minutes", nameof(VenueSettings.MaxVideoMinutes), 3, 20, (settings, number) => settings with { MaxVideoMinutes = number }),
        .. Range("--repeat-minutes", nameof(VenueSettings.RepeatMinutes), 0, 240, (settings, number) => settings with { RepeatMinutes = number }),
        .. Range("--votes-to-remove", nameof(VenueSettings.VotesToRemove), 0, 50, (settings, number) => settings with { VotesToRemove = number }),
        .. Range(
            "--external-searches",
            nameof(VenueSettings.ExternalSearchesPerComanda),
            0,
            50,
            (settings, number) => settings with { ExternalSearchesPerComanda = number }),
    ];

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-01")]
    public async Task O_mesmo_valor_pela_pagina_e_pelo_comando_tem_a_mesma_decisao()
    {
        // Dado dois bares iguais, com a virada às 04:30: um muda pela página, e o outro, pelo comando
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var mirror = await factory.CreateVenueAsync("espelho", "Bar do Rock");
        foreach (var slug in new[] { "rock", "espelho" })
        {
            await factory.RunOkAsync("venue", "--slug", slug, "--night-cutoff", "04:30");
        }

        var ana = await SignInAnaAsync(factory);
        foreach (var (option, text, change, field, message) in Cases)
        {
            // Quando os dois recebem o mesmo valor
            var before = await factory.ReadSettingsAsync("rock");
            var error = (await factory.UpdateSettingsAsync(ana, change(before))).Error;
            string[] command = ["venue", "--slug", "espelho", $"{option}={text}"];
            if (field is null)
            {
                await factory.RunOkAsync(command);
                error.Should().BeNull("{0} aceita \"{1}\"", option, text);
            }
            else
            {
                await factory.RunRefusedAsync(command);
                ShouldBeInvalid(error, (field, message!));
                (await factory.ReadSettingsAsync("rock")).Should().Be(before, "{0} recusa \"{1}\"", option, text);
            }

            // Então os dois bares continuam iguais, com o mesmo endereço e a mesma virada
            var (updated, reference) = ((await factory.FindVenueAsync("rock"))!, (await factory.FindVenueAsync("espelho"))!);
            updated.Should().Be(new VenueInfo(rock.Id, "rock", reference.Name), "{0} \"{1}\" muda o nome igual", option, text);
            reference.Id.Should().Be(mirror.Id);
            var rules = await factory.GetRulesAsync(rock.Id);
            rules.Should().Be(await factory.GetRulesAsync(mirror.Id), "{0} \"{1}\" muda as regras igual", option, text);
            rules.NightCutoff.Should().Be(new TimeOnly(4, 30));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-01")]
    public async Task Aceito_grava_os_sete_ajustes_de_uma_vez_e_so_neste_bar()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        var rules = await factory.GetRulesAsync(rock.Id);
        var settings = new VenueSettings
        {
            Name = "  Bar do Zé & Cia  ",
            ComandaMin = 20,
            ComandaMax = 210,
            MaxPendingPerComanda = 2,
            MaxVideoMinutes = 12,
            RepeatMinutes = 0,
            VotesToRemove = 0,
            ExternalSearchesPerComanda = 9,
            Karaoke = true,
            Genres = Genres.None,
            ExternalSongsOfAnyGenre = false,
        };

        (await factory.UpdateSettingsAsync(await SignInAnaAsync(factory), settings)).Error.Should().BeNull();

        (await factory.FindVenueAsync("rock")).Should().Be(rock with { Name = "Bar do Zé & Cia" });
        (await factory.GetRulesAsync(rock.Id)).Should().Be(rules with
        {
            ComandaMin = 20,
            ComandaMax = 210,
            MaxPendingPerComanda = 2,
            MaxVideoDuration = TimeSpan.FromMinutes(12),
            RepeatWindow = TimeSpan.Zero,
            VotesToRemove = 0,
            ExternalSearchesPerComanda = 9,
        });
        (await factory.FindVenueAsync("samba")).Should().Be(samba);
        (await factory.GetRulesAsync(samba.Id)).Should().Be(rules);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-01")]
    public async Task Recusa_traz_todos_os_campos_errados_e_nao_grava_nem_os_certos()
    {
        await using var factory = new JukerApiFactory(db);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var ana = await SignInAnaAsync(factory);
        var before = await factory.ReadSettingsAsync("rock");

        // Quando só os votos e a duração estão errados, com um nome novo que vale
        var error = (await factory.UpdateSettingsAsync(ana, before with { Name = "Bar Novo", VotesToRemove = 51, MaxVideoMinutes = 2 })).Error;

        // Então a recusa diz os dois, e o nome também não muda
        ShouldBeInvalid(
            error,
            (nameof(VenueSettings.MaxVideoMinutes), "Use um número de 3 a 20."),
            (nameof(VenueSettings.VotesToRemove), "Use um número de 0 a 50."));
        (await factory.ReadSettingsAsync("rock")).Should().Be(before);
    }

    private static async Task<StaffIdentity> SignInAnaAsync(JukerApiFactory factory)
    {
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        return (await factory.OpenSessionAsync("ana", password)).Staff;
    }

    private static void ShouldBeInvalid(Error? error, params (string Field, string Message)[] fields)
    {
        error.Should().NotBeNull();
        (error.Code, error.Message, error.Type).Should().Be(("SETTINGS_INVALID", "Confira os campos marcados.", ErrorType.Validation));
        error.Details.Should().NotBeNull();
        error.Details.Select(detail => (detail.Key, string.Join('|', detail.Value))).Should().BeEquivalentTo(fields);
    }

    // O mínimo, o máximo, um abaixo e um acima.
    private static IEnumerable<(string Option, string Text, Func<VenueSettings, VenueSettings> Change, string? Field, string? Error)> Range(
        string option, string field, int min, int max, Func<VenueSettings, int, VenueSettings> change)
    {
        foreach (var number in new[] { min, max, min - 1, max + 1 })
        {
            var isValid = number >= min && number <= max;
            yield return (
                option,
                number.ToString(CultureInfo.InvariantCulture),
                settings => change(settings, number),
                isValid ? null : field,
                isValid ? null : $"Use um número de {min} a {max}.");
        }
    }
}
