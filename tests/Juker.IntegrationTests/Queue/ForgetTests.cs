using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Cli;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary><c>juker admin forget</c>: apaga a pedido o que uma comanda deixou numa noite (SPEC-0039, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ForgetTests(PostgresFixture db)
{
    private const string Date = "2030-01-01";

    private static readonly DateOnly NextNight = new(2030, 1, 2);

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task So_sai_o_que_a_comanda_deixou_naquela_noite_naquele_bar()
    {
        // Dado a noite de exemplo, com a 12 bloqueada no fim, e outra 12 no samba e na noite seguinte
        await using var site = await GuestSite.OpenAsync(db);
        var (night, samba) = await PrepareAsync(site);
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 12)).Should().Be(5, "são 3 pedidos, 1 bloqueio e 1 entrada");
        var before = await site.Factory.ReadDatabaseAsync();

        // Quando a 12 do rock pede para apagar
        (await ForgetAsync(site, 12)).Should().Be("Apagado: 3 pedidos e 1 entrada da comanda 12 em 01/01/2030.");

        // Então não sobra nada dela, e do resto do banco nada saiu nem mudou
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 12)).Should().Be(0);
        var after = await site.Factory.ReadDatabaseAsync();
        after.Except(before, StringComparer.Ordinal).Should().BeEmpty();
        var gone = before.Except(after, StringComparer.Ordinal).ToList();
        gone.Should().HaveCount(5);
        gone.Where(row => row.StartsWith("queue.", StringComparison.Ordinal)).Should().HaveCount(4);
        gone.Where(row => row.StartsWith("sessions.", StringComparison.Ordinal)).Should().ContainSingle();
        (await CountRowsAsync(site, samba, ExampleNight.Night, 12)).Should().Be(2);
        (await CountRowsAsync(site, site.Rock, NextNight, 12)).Should().Be(2);

        // E no resumo daquela noite aparece silêncio onde a música dela tocou
        var summary = await night.SummaryAsync(ExampleNight.Night);
        summary.Requests.Should().Be(3);
        summary.ComandasRequesting.Should().Be(1);
        summary.LongestSilence.Should().Be(TimeSpan.FromMinutes(5));
        (await night.CountComandasAsync()).Should().Be(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task O_comando_conta_o_que_apagou_e_diz_quando_nao_havia_nada()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await PrepareAsync(site);

        (await ForgetAsync(site, 12)).Should().Be("Apagado: 3 pedidos e 1 entrada da comanda 12 em 01/01/2030.");
        (await ForgetAsync(site, 12)).Should().Be("Nada guardado da comanda 12 em 01/01/2030.");
        (await ForgetAsync(site, 30)).Should().Be("Apagado: 0 pedidos e 1 entrada da comanda 30 em 01/01/2030.");
        (await ForgetAsync(site, 7)).Should().Be("Apagado: 3 pedidos e 2 entradas da comanda 7 em 01/01/2030.");

        // Um pedido só, no singular
        (await site.Factory.RunOkAsync("forget", "--venue", "samba", "--date", Date, "--comanda", "12"))
            .Should().Be("Apagado: 1 pedido e 1 entrada da comanda 12 em 01/01/2030.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task O_comando_recusado_diz_o_motivo_e_nao_apaga_nada()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await PrepareAsync(site);
        var before = await site.Factory.ReadDatabaseAsync();

        (await RefuseAsync("nada", Date)).Should().Be("Não achei esse bar.");
        (await RefuseAsync("rock", "01/01/2030")).Should().Be("Data inválida: use AAAA-MM-DD.");
        (await RefuseAsync("rock", "2030-02-30")).Should().Be("Data inválida: use AAAA-MM-DD.");
        (await RefuseAsync("rock", "2030-01-02")).Should().Be("Essa noite ainda não acabou.");
        (await RefuseAsync("rock", "2030-01-03")).Should().Be("Essa noite ainda não acabou.");

        // E, sem uma das três opções, nem começa
        string[][] options = [["--venue", "rock"], ["--date", Date], ["--comanda", "12"]];
        foreach (var missing in options)
        {
            var result = await site.Factory.RunAdminAsync(["forget", .. options.Where(option => option != missing).SelectMany(option => option)]);
            result.ExitCode.Should().NotBe(0, "falta {0}", missing[0]);
        }

        (await site.Factory.ReadDatabaseAsync()).Should().Equal(before);

        Task<string> RefuseAsync(string slug, string date) =>
            site.Factory.RunRefusedAsync("forget", "--venue", slug, "--date", date, "--comanda", "12");
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-12")]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task A_comanda_que_nao_e_um_numero_a_partir_de_1_e_recusada(string comanda)
    {
        await using var site = await GuestSite.OpenAsync(db);
        await PrepareAsync(site);
        var before = await site.Factory.ReadDatabaseAsync();

        (await site.Factory.RunRefusedAsync("forget", "--venue", "rock", "--date", Date, "--comanda", comanda))
            .Should().Be("Comanda inválida.");

        (await site.Factory.ReadDatabaseAsync()).Should().Equal(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task A_comanda_que_saiu_da_faixa_do_bar_depois_daquela_noite_ainda_e_apagada()
    {
        // Dado a 250, que entrou e pediu quando o bar tinha comandas de 1 a 300
        await using var site = await GuestSite.OpenAsync(db);
        var night = await ExampleNight.PlayAsync(site);
        await night.FinishAsync();
        await night.RequestAsync(await night.EnterAsync(250), "Telefone Mudo");

        // Quando o bar passa a ter só até a 200, e a 250 daquela noite pede para apagar
        night.MoveTo("09:00:00", day: 2);
        await site.Factory.RunOkAsync("venue", "--slug", "rock", "--name", site.Rock.Name, "--comandas", "1-200");
        (await site.Factory.GetRulesAsync(site.Rock.Id)).AcceptsComanda(250).Should().BeFalse();

        // Então o comando responde como sempre, e não sobra nada dela
        (await ForgetAsync(site, 250)).Should().Be("Apagado: 1 pedido e 1 entrada da comanda 250 em 01/01/2030.");
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 250)).Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task O_comando_que_cai_entre_os_dois_modulos_termina_quando_roda_de_novo()
    {
        // Dado a noite de exemplo e as tabelas das entradas fora do ar
        var ct = TestContext.Current.CancellationToken;
        await using var site = await GuestSite.OpenAsync(db);
        var (night, _) = await PrepareAsync(site);
        var connectionString = site.Factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;
        await ModuleTables.ExecuteAsync(connectionString, "ALTER SCHEMA sessions RENAME TO sessoes_fora", ct);

        // Quando a 7 pede para apagar, então os pedidos saem, e o comando não diz que terminou
        (await site.Factory.RunRefusedAsync("forget", "--venue", "rock", "--date", Date, "--comanda", "7")).Should().NotBeEmpty();
        await ModuleTables.ExecuteAsync(connectionString, "ALTER SCHEMA sessoes_fora RENAME TO sessions", ct);
        (await night.SummaryAsync(ExampleNight.Night)).Requests.Should().Be(3);
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 7)).Should().Be(2, "as duas entradas ainda estão lá");

        // E, com as entradas de volta, rodar de novo apaga o que faltou
        (await ForgetAsync(site, 7)).Should().Be("Apagado: 0 pedidos e 2 entradas da comanda 7 em 01/01/2030.");
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 7)).Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task A_musica_da_comanda_que_ainda_toca_na_manha_seguinte_tambem_sai()
    {
        // Dado "Pense em Mim", da 7, que começou às 20:16:50 e ninguém encerrou: a TV foi desligada com ela no meio
        await using var site = await GuestSite.OpenAsync(db);
        var night = await ExampleNight.PlayAsync(site);
        night.MoveTo("09:00:00", day: 2);
        (await site.QueueAsync()).Now.Should().NotBeNull().And.Match<QueueItem>(now => now.Comanda == 7);

        // Quando a 7 pede para apagar, então a música sai de "tocando agora", e não sobra nada dela
        (await ForgetAsync(site, 7)).Should().Be("Apagado: 3 pedidos e 2 entradas da comanda 7 em 01/01/2030.");
        (await site.QueueAsync()).Now.Should().BeNull();
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 7)).Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task O_bloqueio_de_quem_nao_entrou_nem_pediu_sai_sem_entrar_na_conta()
    {
        // Dado a 45, que só foi bloqueada, e a 12, bloqueada também
        await using var site = await GuestSite.OpenAsync(db);
        var night = await ExampleNight.PlayAsync(site);
        await night.FinishAsync();
        await site.BlockAsync(12);
        await site.BlockAsync(45);
        night.MoveTo("09:00:00", day: 2);
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 45)).Should().Be(1);

        // Quando a 45 pede para apagar, então não há o que contar, e o bloqueio some, só o dela
        (await ForgetAsync(site, 45)).Should().Be("Nada guardado da comanda 45 em 01/01/2030.");
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 45)).Should().Be(0);
        (await CountRowsAsync(site, site.Rock, ExampleNight.Night, 12)).Should().Be(5);
    }

    /// <summary>
    /// A noite de exemplo inteira, com a 12 bloqueada às 20:21, uma 12 que entra e pede no samba às 20:22 e outra no rock às 08:00
    /// do dia 2. O relógio para às 09:00.
    /// </summary>
    private static async Task<(ExampleNight Night, VenueInfo Samba)> PrepareAsync(GuestSite site)
    {
        var night = await ExampleNight.PlayAsync(site);
        await night.FinishAsync();
        night.MoveTo("20:21:00");
        await site.BlockAsync(12);
        var samba = await site.Factory.CreateSambaAsync();
        night.MoveTo("20:22:00");
        await night.RequestAsync(await night.EnterAsync(12, samba), "Boate Azul");
        night.MoveTo("08:00:00", day: 2);
        await night.RequestAsync(await night.EnterAsync(12), "Boate Azul");
        night.MoveTo("09:00:00", day: 2);
        return (night, samba);
    }

    private static Task<string> ForgetAsync(GuestSite site, int comanda) => site.Factory.RunOkAsync(
        "forget", "--venue", "rock", "--date", Date, "--comanda", comanda.ToString(CultureInfo.InvariantCulture));

    /// <summary>Quantas linhas têm esta comanda, somando toda tabela de Queue e de Sessions que guarda uma.</summary>
    private static async Task<long> CountRowsAsync(GuestSite site, VenueInfo venue, DateOnly night, int comanda)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var source = NpgsqlDataSource.Create(
            site.Factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!);
        var tables = new List<string>();
        await using (var list = source.CreateCommand(
            """
            SELECT format('%I.%I', table_schema, table_name) FROM information_schema.columns
            WHERE table_schema IN ('queue', 'sessions') AND column_name = 'comanda'
            """))
        await using (var reader = await list.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                tables.Add(reader.GetString(0));
            }
        }

        tables.Should().HaveCountGreaterThanOrEqualTo(3, "pedidos, bloqueios e entradas guardam a comanda");
        var rows = 0L;
        foreach (var table in tables)
        {
            await using var count = source.CreateCommand(
                $"SELECT count(*) FROM {table} WHERE venue_id = $1 AND night = $2 AND comanda = $3");
            count.Parameters.AddWithValue(venue.Id.Value);
            count.Parameters.AddWithValue(night);
            count.Parameters.AddWithValue(comanda);
            rows += (long)(await count.ExecuteScalarAsync(ct))!;
        }

        return rows;
    }
}
