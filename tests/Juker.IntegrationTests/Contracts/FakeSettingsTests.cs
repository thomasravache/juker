using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>O que os dublês respondem à página Ajustes (SPEC-0040, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class FakeSettingsTests(PostgresFixture db)
{
    private static readonly VenueSettings Settings = new()
    {
        Name = "  Bar Novo  ",
        ComandaMin = 10,
        ComandaMax = 200,
        MaxPendingPerComanda = 2,
        MaxVideoMinutes = 12,
        RepeatMinutes = 0,
        VotesToRemove = 7,
        ExternalSearchesPerComanda = 1,
        Karaoke = true,
        Genres = Genres.None,
        ExternalSongsOfAnyGenre = false,
    };

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-01")]
    public async Task FakeVenues_troca_so_o_que_a_equipe_muda_e_so_neste_bar()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado um bar com virada às 04:30
        await using var host = new FakesHost(db);
        var staff = new StaffIdentity(Guid.NewGuid(), host.Venue, "Ana");
        var venue = (await host.Venues.FindAsync(host.Venue, ct))!;
        host.Venues.Add(venue, new VenueRules { ComandaMin = 1, ComandaMax = 300, NightCutoff = new TimeOnly(4, 30) });
        var other = await host.Venues.GetRulesAsync(host.OtherVenue, ct);

        // Quando a equipe salva
        (await host.Venues.UpdateAsync(staff, Settings, ct)).Error.Should().BeNull();

        // Então o nome vem sem os espaços das pontas, e o endereço e a virada são os de antes
        (await host.Venues.FindAsync(host.Venue, ct)).Should().Be(venue with { Name = "Bar Novo" });
        (await host.Venues.GetRulesAsync(host.Venue, ct)).Should().Be(new VenueRules
        {
            ComandaMin = 10,
            ComandaMax = 200,
            MaxPendingPerComanda = 2,
            MaxVideoDuration = TimeSpan.FromMinutes(12),
            RepeatWindow = TimeSpan.Zero,
            VotesToRemove = 7,
            ExternalSearchesPerComanda = 1,
            NightCutoff = new TimeOnly(4, 30),
        });
        (await host.Venues.GetRulesAsync(host.OtherVenue, ct)).Should().Be(other);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-04")]
    public async Task FakeVenues_grava_os_generos_so_neste_bar()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var staff = new StaffIdentity(Guid.NewGuid(), host.Venue, "Ana");
        var other = await host.Venues.GetRulesAsync(host.OtherVenue, ct);
        (await host.Venues.UpdateAsync(staff, Settings, ct)).Error.Should().BeNull();
        var before = await host.Venues.GetRulesAsync(host.Venue, ct);

        // Quando a equipe marca dois gêneros e a caixa do YouTube, então só as duas regras mudam
        var chosen = Settings with { Genres = Genres.Rock | Genres.BluesJazz, ExternalSongsOfAnyGenre = true };
        (await host.Venues.UpdateAsync(staff, chosen, ct)).Error.Should().BeNull();
        (await host.Venues.GetRulesAsync(host.Venue, ct)).Should()
            .Be(before with { Genres = Genres.Rock | Genres.BluesJazz, ExternalSongsOfAnyGenre = true });
        (await host.Venues.GetRulesAsync(host.OtherVenue, ct)).Should().Be(other);

        // E desmarcar tudo desfaz
        (await host.Venues.UpdateAsync(staff, Settings, ct)).Error.Should().BeNull();
        (await host.Venues.GetRulesAsync(host.Venue, ct)).Should().Be(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-01")]
    public async Task FakeVenues_recusa_com_o_texto_do_campo_e_nao_grava_nada()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var staff = new StaffIdentity(Guid.NewGuid(), host.Venue, "Ana");
        var venue = await host.Venues.FindAsync(host.Venue, ct);
        var rules = await host.Venues.GetRulesAsync(host.Venue, ct);

        var error = (await host.Venues.UpdateAsync(staff, Settings with { MaxPendingPerComanda = 11 }, ct)).Error;

        error.Should().NotBeNull();
        (error.Code, error.Message, error.Type).Should().Be(("SETTINGS_INVALID", "Confira os campos marcados.", ErrorType.Validation));
        error.Details.Should().ContainSingle().Which.Key.Should().Be(nameof(VenueSettings.MaxPendingPerComanda));
        (await host.Venues.FindAsync(host.Venue, ct)).Should().Be(venue);
        (await host.Venues.GetRulesAsync(host.Venue, ct)).Should().Be(rules);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task FakeStaffAccounts_troca_a_senha_e_encerra_so_as_outras_sessoes_da_pessoa()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado a Ana com duas sessões e o Beto com uma
        await using var host = new FakesHost(db);
        var ana = new StaffIdentity(Guid.NewGuid(), host.Venue, "Ana");
        var beto = new StaffIdentity(Guid.NewGuid(), host.Venue, "Beto");
        var old = Guid.NewGuid().ToString("N");
        host.Staff.Add(ana, "ana", old);
        host.Staff.Add(beto, "beto", old);
        var kept = (await host.Staff.SignInAsync("ana", old, "rede", ct)).Value.Token;
        var left = (await host.Staff.SignInAsync("ana", old, "rede", ct)).Value.Token;
        var other = (await host.Staff.SignInAsync("beto", old, "rede", ct)).Value.Token;

        // Quando a senha atual está errada, então nada muda
        var error = (await host.Staff.ChangePasswordAsync(ana, "errada", kept, ct)).Error;
        error.Should().Be(new Error("PASSWORD_WRONG", "A senha atual não confere.", ErrorType.Unauthorized));
        (await host.Staff.FindSessionAsync(left, ct)).Should().Be(ana);

        // E com a certa, só a nova entra, e só a outra sessão dela acaba
        var changed = await host.Staff.ChangePasswordAsync(ana, old, kept, ct);
        changed.Error.Should().BeNull();
        (await host.Staff.SignInAsync("ana", old, "rede", ct)).IsFailure.Should().BeTrue("a senha antiga não entra mais");
        (await host.Staff.SignInAsync("ana", changed.Value, "rede", ct)).IsSuccess.Should().BeTrue("a senha nova entra");
        (await host.Staff.SignInAsync("beto", old, "rede", ct)).IsSuccess.Should().BeTrue("a senha do Beto é a mesma");
        (await host.Staff.FindSessionAsync(kept, ct)).Should().Be(ana);
        (await host.Staff.FindSessionAsync(left, ct)).Should().BeNull();
        (await host.Staff.FindSessionAsync(other, ct)).Should().Be(beto);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-04")]
    public async Task FakeCatalog_lista_as_vetadas_deste_bar_em_ordem_de_titulo()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado duas vetadas neste bar, uma no outro, uma livre e o veto de uma que não está no catálogo
        await using var host = new FakesHost(db);
        var zombie = host.AddSong("Zombie");
        var anna = host.AddSong("Anna Júlia");
        var other = host.AddSong("Boate Azul");
        host.AddSong("Evidências");
        await host.Catalog.SetBannedAsync(host.Venue, zombie.MediaId, banned: true, ct);
        await host.Catalog.SetBannedAsync(host.Venue, anna.MediaId, banned: true, ct);
        await host.Catalog.SetBannedAsync(host.Venue, Guid.NewGuid(), banned: true, ct);
        await host.Catalog.SetBannedAsync(host.OtherVenue, other.MediaId, banned: true, ct);

        (await host.Catalog.ListBannedAsync(host.Venue, ct)).Should().Equal(anna with { Playable = false }, zombie with { Playable = false });

        // E a devolvida sai da lista
        await host.Catalog.SetBannedAsync(host.Venue, anna.MediaId, banned: false, ct);
        (await host.Catalog.ListBannedAsync(host.Venue, ct)).Should().Equal(zombie with { Playable = false });
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-06")]
    public async Task FakePlayback_desconecta_so_a_TV_deste_bar_e_repetir_nao_faz_nada()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var tv = await host.Playback.ConnectTvAsync(host.Venue, ct);
        var other = await host.Playback.ConnectTvAsync(host.OtherVenue, ct);

        for (var time = 0; time < 2; time++)
        {
            await host.Playback.DisconnectTvAsync(host.Venue, ct);

            (await host.Playback.GetStatusAsync(host.Venue, ct)).Connected.Should().BeFalse();
            (await host.Playback.FindTvAsync(tv.Token, ct)).Should().BeNull();
        }

        (await host.Playback.GetStatusAsync(host.OtherVenue, ct)).Connected.Should().BeTrue();
        (await host.Playback.FindTvAsync(other.Token, ct)).Should().Be(other.Tv);
    }
}
