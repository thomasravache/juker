using System.Collections.Concurrent;
using AwesomeAssertions;
using Juker.Infrastructure.Cli;
using Juker.Infrastructure.Jobs;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Cli;

[Trait("Category", "Integration")]
public sealed class FactoryShortcutsTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0034:IT-06")]
    public async Task RunAdminAsync_devolve_codigo_resultado_e_erros_do_comando()
    {
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services
            .AddSingleton<ExecutedCommands>()
            .AddAdminCommand<DoubleCommand>()
            .AddAdminCommand<EchoCommand>());

        // Comando que deu certo: o resultado, sem linha de log no meio
        var worked = await factory.RunAdminAsync(["dobro", "--n", "4"]);
        worked.ExitCode.Should().Be(0);
        worked.Output.Trim().Should().Be("8");
        worked.Error.Should().BeEmpty();

        // Comando recusado: saída 1 e o texto em Error
        var refused = await factory.RunAdminAsync(["dobro", "--n", "11"]);
        refused.ExitCode.Should().Be(1);
        refused.Output.Should().BeEmpty();
        refused.Error.Should().Contain("--n vai de 1 a 10.");

        // Comando que lê a entrada
        var echoed = await factory.RunAdminAsync(["eco"], "linha 1");
        echoed.ExitCode.Should().Be(0);
        echoed.Output.Trim().Should().Be("linha 1");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-06")]
    public async Task RunDailyJobsAsync_roda_todas_na_ordem_e_lanca_no_fim_com_o_nome_da_que_falhou()
    {
        // Dado duas tarefas, com a primeira falhando na primeira rodada
        var round = new Round { FirstFails = true };
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services
            .AddSingleton(round)
            .AddDailyJob<FirstJob>()
            .AddDailyJob<SecondJob>());

        // Quando a rodada é pedida, então as duas rodam e a exceção diz qual falhou
        var run = () => factory.RunDailyJobsAsync();
        (await run.Should().ThrowAsync<Exception>()).Which.Message.Should().Contain("limpar-primeira").And.NotContain("limpar-segunda");
        round.Names.Should().Equal("limpar-primeira", "limpar-segunda");

        // E, sem falha, ela só roda as duas de novo
        round.FirstFails = false;
        await factory.RunDailyJobsAsync();
        round.Names.Should().Equal("limpar-primeira", "limpar-segunda", "limpar-primeira", "limpar-segunda");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-06")]
    public async Task UseSetting_muda_a_configuracao_do_host_e_recusa_a_mudanca_tardia()
    {
        await using var factory = new JukerApiFactory(db);
        factory.UseSetting("Teste:Chave", "valor");

        // Quando o host sobe, então a configuração do teste vale, e o banco e as tarefas não rodam sozinhos
        var configuration = factory.Services.GetRequiredService<IConfiguration>();
        configuration["Teste:Chave"].Should().Be("valor");
        configuration.GetValue("Database:MigrateOnStartup", defaultValue: true).Should().BeFalse();
        configuration.GetValue("DailyJobs:Enabled", defaultValue: true).Should().BeFalse();

        // E uma mudança com o host já criado é recusada
        var late = () => factory.UseSetting("Teste:Chave", "outro");
        late.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Be("UseSetting deve ser chamado antes de o host ser criado (CreateClient/Services).");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-06")]
    public async Task UseSetting_do_teste_vale_mais_que_o_padrao_da_factory()
    {
        await using var factory = new JukerApiFactory(db);
        factory.UseSetting("Database:MigrateOnStartup", "true");

        factory.Services.GetRequiredService<IConfiguration>().GetValue<bool>("Database:MigrateOnStartup").Should().BeTrue();
    }

    private sealed class Round
    {
        private readonly ConcurrentQueue<string> _names = new();

        public bool FirstFails { get; set; }

        public IReadOnlyList<string> Names => [.. _names];

        public void Add(string name) => _names.Enqueue(name);
    }

    private sealed class FirstJob(Round round) : IDailyJob
    {
        public string Name => "limpar-primeira";

        public Task RunAsync(CancellationToken cancellationToken)
        {
            round.Add(Name);
            return round.FirstFails ? throw new InvalidOperationException("sem espaço") : Task.CompletedTask;
        }
    }

    private sealed class SecondJob(Round round) : IDailyJob
    {
        public string Name => "limpar-segunda";

        public Task RunAsync(CancellationToken cancellationToken)
        {
            round.Add(Name);
            return Task.CompletedTask;
        }
    }
}
