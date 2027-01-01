using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>As músicas vetadas e "Voltar a tocar" na página Ajustes (SPEC-0040, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class SettingsBanTests(PostgresFixture db)
{
    private const string Outside = "Zabumba";

    private static readonly FakeVideo Erased = new("vetado00001", "Forró Vetado");
    private static readonly FakeVideo Free = new("tocabem0002", "Forró Bom");

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-04")]
    public async Task Lista_traz_so_as_deste_bar_e_a_devolvida_volta_a_busca()
    {
        // Dado uma música de fora vetada no Rock, que a limpeza de 30 dias já apagou
        using var youtube = new ScriptedYouTube().Finds(Outside, Erased, Free);
        await using var site = await AdminSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        var samba = await site.Factory.CreateSambaAsync();
        var found = (await site.Factory.FindOutsideAsync(site.Rock, 12, Outside)).Items.Single(item => string.Equals(item.ExternalId, Erased.Id, StringComparison.Ordinal));
        await site.Factory.SetBannedAsync(site.Rock, found.MediaId, banned: true);
        site.Factory.Time.Advance(TimeSpan.FromDays(31));
        await site.Factory.RunDailyJobsAsync();
        (await site.Factory.FindSongAsync(site.Rock, found.MediaId)).Should().BeNull("a limpeza apagou a música");

        // E "Zombie" e "Anna Júlia" vetadas no Rock, com outra vetada no Samba
        await site.AddSongsAsync(["Zombie", "Anna Júlia", "Boate Azul"]);
        var (zombie, anna, other) = (await site.SongAsync("Zombie"), await site.SongAsync("Anna Júlia"), await site.SongAsync("Boate Azul"));
        await site.Factory.SetBannedAsync(site.Rock, zombie.MediaId, banned: true);
        await site.Factory.SetBannedAsync(site.Rock, anna.MediaId, banned: true);
        await site.Factory.SetBannedAsync(samba, other.MediaId, banned: true);

        // Quando a Ana abre os ajustes, então vê só as duas, em ordem de título. O texto é o da lista inteira: a apagada ficou sem
        // título no banco, e procurar pelo nome dela não a acharia
        using var ana = await site.EnterAsync();
        var page = await ana.OpenSettingsAsync();
        page.ValuesOf("mediaId").Should().Equal($"{anna.MediaId}", $"{zombie.MediaId}");
        page.Section("Músicas que não tocam aqui").Should().Be(
            $"Músicas que não tocam aqui Anna Júlia {AdminSite.Artist} Voltar a tocar Zombie {AdminSite.Artist} Voltar a tocar");

        // Quando devolve "Zombie" duas vezes, então as duas dão certo
        for (var time = 0; time < 2; time++)
        {
            (await ana.SendAsync(SettingsSteps.BringBack, ("mediaId", zombie.MediaId))).ShouldGoTo($"{SettingsSteps.Address}?feito=musica");
        }

        // E ela volta à busca do Rock, com "Anna Júlia" ainda vetada
        var after = await ana.GetAsync($"{SettingsSteps.Address}?feito=musica");
        after.ShouldBeOk().Text.Should().Contain("A música voltou a tocar aqui.");
        after.ValuesOf("mediaId").Should().Equal($"{anna.MediaId}");
        (await site.PlayableAsync()).Should().BeEquivalentTo("Zombie", "Boate Azul");
        (await site.PlayableAsync(samba)).Should().BeEquivalentTo("Zombie", "Anna Júlia");

        // E o veto da apagada continua, mesmo fora da lista
        (await site.Factory.FindOutsideAsync(site.Rock, 7, Outside)).Items.Select(item => item.ExternalId).Should().Equal(Free.Id);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-04")]
    public async Task Acento_e_maiuscula_nao_mudam_o_lugar_do_titulo()
    {
        await using var site = await AdminSite.OpenAsync(db);
        string[] sorted = ["abelha", "Dado", "Évora", "Zebra"];
        await site.AddSongsAsync(sorted.Reverse());
        var ids = new List<string>();
        foreach (var title in sorted)
        {
            var song = await site.SongAsync(title);
            await site.Factory.SetBannedAsync(site.Rock, song.MediaId, banned: true);
            ids.Add($"{song.MediaId}");
        }

        using var ana = await site.EnterAsync();
        (await ana.OpenSettingsAsync()).ValuesOf("mediaId").Should().Equal(ids);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-04")]
    public async Task MediaId_errado_ou_vetado_so_no_outro_bar_nao_muda_nada()
    {
        // Dado uma música vetada em cada bar
        await using var site = await AdminSite.OpenAsync(db);
        var samba = await site.Factory.CreateSambaAsync();
        await site.AddSongsAsync(["Zombie", "Boate Azul"]);
        var (zombie, other) = (await site.SongAsync("Zombie"), await site.SongAsync("Boate Azul"));
        await site.Factory.SetBannedAsync(site.Rock, zombie.MediaId, banned: true);
        await site.Factory.SetBannedAsync(samba, other.MediaId, banned: true);
        using var ana = await site.EnterAsync();

        // Quando o formulário traz a do outro bar, uma que não existe, um texto qualquer, nada ou nem o campo
        (string, object)[][] forms = [[("mediaId", other.MediaId)], [("mediaId", Guid.NewGuid())], [("mediaId", "abc")], [("mediaId", "")], []];
        foreach (var form in forms)
        {
            (await ana.SendAsync(SettingsSteps.BringBack, form)).Status
                .Should().BeOneOf([HttpStatusCode.SeeOther, HttpStatusCode.UnprocessableEntity], "o envio foi [{0}]", string.Join(", ", form));
        }

        // Então os dois vetos continuam
        (await ana.OpenSettingsAsync()).ValuesOf("mediaId").Should().Equal($"{zombie.MediaId}");
        (await site.PlayableAsync()).Should().Equal("Boate Azul");
        (await site.PlayableAsync(samba)).Should().Equal("Zombie");
    }
}
