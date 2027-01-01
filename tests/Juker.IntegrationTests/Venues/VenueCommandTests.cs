using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Venues;

[Trait("Category", "Integration")]
public sealed class VenueCommandTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0011:IT-01")]
    [Trait("Spec", "SPEC-0055:IT-01")]
    [Trait("Spec", "SPEC-0057:IT-04")]
    public async Task Bar_criado_pelo_comando_e_achado_com_as_regras_padrao()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new JukerApiFactory(db);

        // Quando o bar é criado só com o que é obrigatório
        var output = await factory.RunOkAsync("venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "1-300");

        // Então a saída é a do contrato, com o caminho no lugar do endereço
        output.Should().Be(
            """
            Bar criado: Bar do Rock (rock)

            Regras da noite
              Comandas: 1 a 300
              Músicas esperando por comanda: 3
              Duração máxima do vídeo: 10 min
              Espera para repetir uma música: 60 min
              Virada da noite: 06:00
              Buscas no YouTube por comanda: 5
              Votos contra que tiram a música da fila: 5
              Modo karaokê: ligado
              Gêneros: todos

            Link do cliente: /b/rock
            Equipe: ninguém ainda
            """);

        // E as três leituras acham o bar, na mesma requisição
        await using var scope = factory.Services.CreateAsyncScope();
        var venues = scope.ServiceProvider.GetRequiredService<IVenuesModule>();
        var rock = await venues.FindBySlugAsync("rock", ct);
        rock.Should().NotBeNull();
        rock.Slug.Should().Be("rock");
        rock.Name.Should().Be("Bar do Rock");
        (await venues.FindBySlugAsync("Rock", ct)).Should().Be(rock);
        (await venues.FindAsync(rock.Id, ct)).Should().Be(rock);

        var rules = await venues.GetRulesAsync(rock.Id, ct);
        rules.ComandaMin.Should().Be(1);
        rules.ComandaMax.Should().Be(300);
        rules.MaxPendingPerComanda.Should().Be(3);
        rules.MaxVideoDuration.Should().Be(TimeSpan.FromMinutes(10));
        rules.RepeatWindow.Should().Be(TimeSpan.FromMinutes(60));
        rules.NightCutoff.Should().Be(new TimeOnly(6, 0));
        rules.TimeZoneId.Should().Be("America/Sao_Paulo");

        // E bar que não existe é nulo nas buscas e exceção nas regras
        var unknown = new VenueId(Guid.NewGuid());
        (await venues.FindBySlugAsync("nada", ct)).Should().BeNull();
        (await venues.FindAsync(unknown, ct)).Should().BeNull();
        var rulesOfUnknown = () => venues.GetRulesAsync(unknown, ct);
        await rulesOfUnknown.Should().ThrowAsync<InvalidOperationException>();

        // E nada disso escolheu o bar da requisição
        scope.ServiceProvider.GetRequiredService<TenantScope>().VenueId.Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-01")]
    public async Task Todas_as_opcoes_informadas_na_criacao_valem_e_os_links_levam_o_endereco_publico()
    {
        await using var factory = new JukerApiFactory(db);
        factory.UseSetting("Juker:PublicUrl", "https://juker.exemplo");

        // Quando o bar nasce com todas as regras escolhidas
        var venue = await factory.RunOkAsync(
            "venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "10-20", "--max-pending", "5",
            "--max-minutes", "7", "--repeat-minutes", "0", "--night-cutoff", "04:30");
        var staff = await factory.RunOkAsync("staff", "--venue", "rock", "--user", "ana", "--name", "Ana");

        // Então cada uma vale
        var rock = await factory.FindVenueAsync("rock");
        (await factory.GetRulesAsync(rock!.Id)).Should().Be(new VenueRules
        {
            ComandaMin = 10,
            ComandaMax = 20,
            MaxPendingPerComanda = 5,
            MaxVideoDuration = TimeSpan.FromMinutes(7),
            RepeatWindow = TimeSpan.Zero,
            NightCutoff = new TimeOnly(4, 30),
        });

        // E os dois links levam o endereço do site
        venue.Should().Contain("Link do cliente: https://juker.exemplo/b/rock");
        staff.Should().Contain("Painel: https://juker.exemplo/admin/entrar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-02")]
    [Trait("Spec", "SPEC-0055:IT-01")]
    [Trait("Spec", "SPEC-0057:IT-04")]
    public async Task Regra_alterada_pelo_comando_vale_na_leitura_seguinte_e_repetir_da_no_mesmo()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado o bar com as regras já lidas por este host
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var before = await factory.GetRulesAsync(rock.Id);
        before.ComandaMax.Should().Be(300);

        // Quando o mesmo comando muda duas regras, duas vezes
        string[] change = ["venue", "--slug", "rock", "--comandas", "1-400", "--night-cutoff", "05:00"];
        var first = await factory.RunOkAsync(change);
        var changed = await factory.GetRulesAsync(rock.Id);
        var second = await factory.RunOkAsync(change);

        // Então as saídas são iguais, e só as duas regras mudaram, já na leitura seguinte
        const string State =
            """

            Regras da noite
              Comandas: 1 a 400
              Músicas esperando por comanda: 3
              Duração máxima do vídeo: 10 min
              Espera para repetir uma música: 60 min
              Virada da noite: 05:00
              Buscas no YouTube por comanda: 5
              Votos contra que tiram a música da fila: 5
              Modo karaokê: ligado
              Gêneros: todos

            Link do cliente: /b/rock
            Equipe: ninguém ainda
            """;
        first.Should().Be("Bar alterado: Bar do Rock (rock)\n" + State);
        second.Should().Be(first);
        var expected = before with { ComandaMax = 400, NightCutoff = new TimeOnly(5, 0) };
        changed.Should().Be(expected);

        // E, só com --slug, o comando mostra o mesmo estado sem mudar nada
        (await factory.RunOkAsync("venue", "--slug", "rock")).Should().Be("Bar: Bar do Rock (rock)\n" + State);
        (await factory.GetRulesAsync(rock.Id)).Should().Be(expected);
        (await factory.FindVenueAsync("rock")).Should().Be(rock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-02")]
    public async Task O_mesmo_comando_varias_vezes_ao_mesmo_tempo_cria_o_bar_uma_vez_so()
    {
        await using var factory = new JukerApiFactory(db);

        // Quando o mesmo comando sai várias vezes no mesmo instante, com o bar ainda por criar
        var outputs = await factory.RunTogetherAsync("venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "1-300");

        // Então um cria e os outros já o acham
        outputs.Should().ContainSingle(output => output.StartsWith("Bar criado: Bar do Rock (rock)\n", StringComparison.Ordinal));
        outputs.Count(output => output.StartsWith("Bar alterado: Bar do Rock (rock)\n", StringComparison.Ordinal))
            .Should().Be(outputs.Count - 1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-03")]
    public async Task Comando_recusado_diz_o_primeiro_erro_e_nao_grava_nada()
    {
        const string Incomplete = "Para criar o bar, informe --name e --comandas.";
        const string MaxPending = "--max-pending vai de 1 a 10.";
        await using var factory = new JukerApiFactory(db);

        // Dado só o Bar do Rock
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var rules = await factory.GetRulesAsync(rock.Id);

        // Quando falta o que é preciso para criar outro, então o texto diz o que informar
        (await factory.RunRefusedAsync("venue", "--slug", "novo")).Should().Be(Incomplete);
        (await factory.RunRefusedAsync("venue", "--slug", "novo", "--name", "Bar Novo")).Should().Be(Incomplete);
        (await factory.RunRefusedAsync("venue", "--slug", "novo", "--comandas", "1-300")).Should().Be(Incomplete);

        // E opção errada vem antes: só o texto dela
        (await factory.RunRefusedAsync("venue", "--slug", "novo", "--max-pending", "11")).Should().Be(MaxPending);

        // E, no bar que existe, só o texto da primeira opção errada, na ordem da tabela
        (await factory.RunRefusedAsync("venue", "--slug", "rock", "--name", "Outro", "--max-pending", "dez")).Should().Be(MaxPending);
        (await factory.RunRefusedAsync("venue", "--slug", "rock", "--name", "Outro", "--max-pending", "11", "--comandas", "300-1"))
            .Should().Be("Comandas inválidas: use mínimo-máximo, de 1 a 99999, como 1-300.");

        // E nada foi gravado, nem a opção que estava certa
        (await factory.FindVenueAsync("novo")).Should().BeNull();
        (await factory.FindVenueAsync("rock")).Should().Be(rock);
        (await factory.GetRulesAsync(rock.Id)).Should().Be(rules);
    }
}
