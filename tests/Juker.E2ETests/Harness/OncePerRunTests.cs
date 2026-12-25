using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Harness;

[Trait("Category", "Unit")]
public sealed class OncePerRunTests
{
    [Fact]
    [Trait("Spec", "SPEC-0031:UT-03")]
    public async Task Duas_classes_em_sequencia_usam_a_mesma_subida_e_o_desligamento_so_vem_no_fim()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um AppHost de mentira que conta subidas e desligamentos
        var counts = new Counts();
        var run = new OncePerRun<FakeAppHost>(_ => Task.FromResult(new FakeAppHost(counts)));

        // Quando duas classes o usam, uma depois da outra
        var first = await run.GetAsync(cancellationToken);
        var second = await run.GetAsync(cancellationToken);

        // Então as duas recebem o mesmo, com uma subida só e nenhum desligamento
        second.Should().BeSameAs(first);
        counts.Should().BeEquivalentTo(new { Starts = 1, Stops = 0 });

        // E, no fim da execução, ele é desligado uma vez
        await run.DisposeAsync();
        counts.Should().BeEquivalentTo(new { Starts = 1, Stops = 1 });
    }

    [Fact]
    [Trait("Spec", "SPEC-0031:UT-03")]
    public async Task Execucao_em_que_ninguem_pede_o_AppHost_termina_sem_subir_e_sem_erro()
    {
        // Dado um AppHost de mentira que nenhuma classe pede
        var counts = new Counts();
        var run = new OncePerRun<FakeAppHost>(_ => Task.FromResult(new FakeAppHost(counts)));

        // Quando a execução termina
        await run.DisposeAsync();

        // Então não houve subida nem desligamento
        counts.Should().BeEquivalentTo(new { Starts = 0, Stops = 0 });
    }

    [Fact]
    [Trait("Spec", "SPEC-0031:UT-03")]
    public void O_assembly_dos_E2E_tem_a_fixture_que_desliga_o_AppHost_no_fim_da_execucao()
    {
        // Dado o assembly dos E2E, quando as fixtures de assembly são lidas, então uma delas é do Juker.TestKit.E2E
        typeof(OncePerRunTests).Assembly.GetCustomAttributes(typeof(AssemblyFixtureAttribute), inherit: false)
            .Cast<AssemblyFixtureAttribute>()
            .Should().Contain(
                fixture => fixture.AssemblyFixtureType.Assembly == typeof(AspireAppFixture).Assembly,
                "sem uma fixture de assembly, ninguém desliga o AppHost no fim da execução");
    }

    private sealed class Counts
    {
        public int Starts { get; set; }

        public int Stops { get; set; }
    }

    private sealed class FakeAppHost : IAsyncDisposable
    {
        private readonly Counts _counts;

        public FakeAppHost(Counts counts)
        {
            _counts = counts;
            _counts.Starts++;
        }

        public ValueTask DisposeAsync()
        {
            _counts.Stops++;
            return ValueTask.CompletedTask;
        }
    }
}
