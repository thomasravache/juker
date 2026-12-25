using System.CommandLine;
using System.Globalization;
using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Cli;

[Trait("Category", "Unit")]
public sealed class AdminCommandRunnerTests
{
    private static readonly string[] ProbeCommands = ["dobro", "recusa", "sete", "eco"];

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-02")]
    public async Task Comando_que_deu_certo_sai_com_0_e_o_resultado_no_stdout()
    {
        await using var provider = BuildProvider();

        var (exitCode, output, error) = await RunAsync(provider, "dobro --n 4");

        exitCode.Should().Be(0);
        output.Trim().Should().Be("8");
        error.Should().BeEmpty();
    }

    [Theory]
    [InlineData("--help", "dobro")]
    [InlineData("dobro --help", "--n")]
    [Trait("Spec", "SPEC-0034:UT-02")]
    public async Task Ajuda_sai_com_0_e_so_no_stdout(string arguments, string mentioned)
    {
        await using var provider = BuildProvider();

        var (exitCode, output, error) = await RunAsync(provider, arguments);

        exitCode.Should().Be(0);
        output.Should().Contain(mentioned);
        error.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-02")]
    public async Task Regra_que_recusa_sai_com_1_e_o_texto_no_stderr()
    {
        await using var provider = BuildProvider();

        var (exitCode, output, error) = await RunAsync(provider, "recusa");

        exitCode.Should().Be(1);
        output.Should().BeEmpty();
        error.Trim().Should().Be("Não achei esse bar.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-02")]
    public async Task Comando_que_devolve_outro_numero_sai_com_1()
    {
        await using var provider = BuildProvider();

        var (exitCode, _, _) = await RunAsync(provider, "sete");

        exitCode.Should().Be(1);
    }

    [Theory]
    [InlineData("dobo")]
    [InlineData("dobro")]
    [InlineData("dobro --n 11")]
    [InlineData("dobro --n x")]
    [InlineData("dobro --x 1")]
    [Trait("Spec", "SPEC-0034:UT-02")]
    public async Task Argumento_recusado_sai_com_1_stdout_vazio_e_o_erro_no_stderr(string arguments)
    {
        await using var provider = BuildProvider();

        var (exitCode, output, error) = await RunAsync(provider, arguments);

        // Nem a ajuda nem as sugestões da biblioteca acompanham o erro: elas sairiam no stdout
        exitCode.Should().Be(1);
        output.Should().BeEmpty();
        error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-02")]
    public async Task Valor_recusado_pela_validacao_do_comando_mostra_o_texto_dele()
    {
        await using var provider = BuildProvider();

        var (_, _, error) = await RunAsync(provider, "dobro --n 11");

        error.Should().Contain("--n vai de 1 a 10.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-02")]
    public async Task Sem_comando_sai_com_1_e_o_stdout_lista_os_comandos()
    {
        await using var provider = BuildProvider();

        var (exitCode, output, _) = await RunAsync(provider, []);

        exitCode.Should().Be(1);
        output.Should().ContainAll(ProbeCommands);
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-03")]
    public async Task Entrada_resultado_e_aviso_ficam_cada_um_no_seu_lugar_e_arroba_e_texto_comum()
    {
        await using var provider = BuildProvider();

        var (exitCode, output, error) = await RunAsync(provider, ["eco", "--name", "@BarDoRock"], "linha 1\nlinha 2");

        exitCode.Should().Be(0);
        output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Should().Equal("linha 1", "linha 2", "@BarDoRock");
        error.Trim().Should().Be("eco pronto");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-04")]
    public async Task Comando_que_quebra_sai_com_1_mostra_so_a_mensagem_e_guarda_a_excecao_no_log()
    {
        using var log = new RecordedLog();
        await using var provider = BuildProvider(services => services.AddAdminCommand<BrokenCommand>(), log);

        var (exitCode, output, error) = await RunAsync(provider, "quebra");

        exitCode.Should().Be(1);
        output.Trim().Should().Be("parte 1");
        error.Trim().Should().Be("Algo deu errado: disco cheio");
        log.Errors.Should().ContainSingle()
            .Which.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("disco cheio");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-05")]
    public async Task Cada_execucao_tem_o_seu_servico_descartado_quando_ela_termina()
    {
        var uses = new List<(ScopedTool Tool, bool DisposedWhileRunning)>();
        await using var provider = BuildProvider(services => services
            .AddSingleton(uses)
            .AddScoped<ScopedTool>()
            .AddAdminCommand<ToolCommand>());

        for (var execution = 1; execution <= 2; execution++)
        {
            (await RunAsync(provider, "usa")).ExitCode.Should().Be(0);

            uses.Should().HaveCount(execution);
            uses[^1].DisposedWhileRunning.Should().BeFalse();
            uses[^1].Tool.Disposed.Should().BeTrue("a execução {0} terminou", execution);
        }

        uses[1].Tool.Should().NotBeSameAs(uses[0].Tool);
    }

    private static ServiceProvider BuildProvider(Action<IServiceCollection>? configure = null, RecordedLog? log = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging =>
        {
            if (log is not null)
            {
                logging.AddProvider(log);
            }
        });
        services.AddJukerInfrastructure(new ConfigurationBuilder().Build());
        services.AddAdminCommand<DoubleCommand>();
        services.AddAdminCommand<RefuseCommand>();
        services.AddAdminCommand<SevenCommand>();
        services.AddAdminCommand<EchoCommand>();
        configure?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static Task<(int ExitCode, string Output, string Error)> RunAsync(ServiceProvider provider, string arguments) =>
        RunAsync(provider, arguments.Split(' '));

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(ServiceProvider provider, string[] arguments, string input = "")
    {
        using var reader = new StringReader(input);
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        await using var error = new StringWriter(CultureInfo.InvariantCulture);

        var exitCode = await provider.GetRequiredService<AdminCommandRunner>()
            .RunAsync(arguments, new AdminConsole(reader, output, error), TestContext.Current.CancellationToken);

        return (exitCode, output.ToString(), error.ToString());
    }

    // O exemplo da seção 6 da spec.
    private sealed class DoubleCommand : IAdminCommand
    {
        public Command Create(AdminConsole console)
        {
            var n = new Option<int>("--n") { Description = "Número de 1 a 10", Required = true };
            n.Validators.Add(r =>
            {
                if (r.GetValueOrDefault<int>() is < 1 or > 10)
                {
                    r.AddError("--n vai de 1 a 10.");
                }
            });
            var command = new Command("dobro", "Mostra o dobro do número") { n };
            command.SetAction(async (parse, cancellationToken) =>
            {
                await console.Out.WriteLineAsync((parse.GetValue(n) * 2).ToString(CultureInfo.InvariantCulture));
                return 0;
            });
            return command;
        }
    }

    private sealed class RefuseCommand : IAdminCommand
    {
        public Command Create(AdminConsole console)
        {
            var command = new Command("recusa", "Recusa pela regra");
            command.SetAction(async (_, cancellationToken) =>
            {
                await console.Error.WriteLineAsync("Não achei esse bar.");
                return 1;
            });
            return command;
        }
    }

    private sealed class SevenCommand : IAdminCommand
    {
        public Command Create(AdminConsole console)
        {
            var command = new Command("sete", "Devolve 7");
            command.SetAction((_, cancellationToken) => Task.FromResult(7));
            return command;
        }
    }

    private sealed class EchoCommand : IAdminCommand
    {
        public Command Create(AdminConsole console)
        {
            var name = new Option<string>("--name") { Description = "Nome", Required = true };
            var command = new Command("eco", "Repete a entrada e o nome") { name };
            command.SetAction(async (parse, cancellationToken) =>
            {
                await console.Out.WriteLineAsync(await console.In.ReadToEndAsync(cancellationToken));
                await console.Out.WriteLineAsync(parse.GetValue(name));
                await console.Error.WriteLineAsync("eco pronto");
                return 0;
            });
            return command;
        }
    }

    private sealed class BrokenCommand : IAdminCommand
    {
        public Command Create(AdminConsole console)
        {
            var command = new Command("quebra", "Escreve e quebra");
            command.SetAction(async (_, cancellationToken) =>
            {
                await console.Out.WriteLineAsync("parte 1");
                throw new InvalidOperationException("disco cheio");
            });
            return command;
        }
    }

    private sealed class ToolCommand(ScopedTool tool, List<(ScopedTool Tool, bool DisposedWhileRunning)> uses) : IAdminCommand
    {
        public Command Create(AdminConsole console)
        {
            var command = new Command("usa", "Usa um serviço de escopo");
            command.SetAction((_, cancellationToken) =>
            {
                uses.Add((tool, tool.Disposed));
                return Task.FromResult(0);
            });
            return command;
        }
    }

    private sealed class ScopedTool : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
