using AwesomeAssertions;
using Juker.BuildingBlocks.UnitTests.Tenancy;
using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

[Trait("Category", "Unit")]
public sealed class OutboxOptInTests
{
    private const string OutboxDisabled = "O módulo unit_test levantou um evento, mas o outbox dele está desligado (UsesOutbox).";

    [Fact]
    [Trait("Spec", "SPEC-0033:UT-05")]
    public async Task Modulo_sem_outbox_nao_tem_as_duas_tabelas_no_modelo()
    {
        // Dado um módulo que não pediu outbox
        await using var services = BuildServices(new ConnectionOpeningProbe());
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<NoOutboxDbContext>();

        // Então o modelo só tem a tabela dele
        context.Model.GetRelationalModel().Tables.Select(table => table.Name).Should().Equal("notes");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0033:UT-05")]
    public async Task Evento_num_modulo_sem_outbox_e_erro_na_hora_sem_abrir_conexao(bool useAsync)
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado um módulo sem outbox, num banco que não existe, com um item que levantou um evento
        var probe = new ConnectionOpeningProbe();
        await using var services = BuildServices(probe);
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<NoOutboxDbContext>();
        context.Notes.Add(new Note(Guid.NewGuid()));

        // Quando o item é salvo
        var save = async () => useAsync ? await context.SaveChangesAsync(ct) : context.SaveChanges();

        // Então é erro com o nome do módulo, antes de qualquer conexão
        await save.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage(OutboxDisabled);
        probe.Openings.Should().Be(0);
    }

    private static ServiceProvider BuildServices(ConnectionOpeningProbe probe)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                // Nenhum servidor responde neste host: o teste prova que nenhuma conexão é tentada.
                ["ConnectionStrings:juker"] = "Host=juker-placeholder.invalid;Database=juker_unit;Timeout=1",
            })
            .Build();

        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddLogging()
            .AddScoped<ITenantContext>(_ => new FixedTenantContext(null))
            .AddJukerInfrastructure(configuration)
            .AddModuleDbContext<NoOutboxDbContext>()
            .ConfigureDbContext<NoOutboxDbContext>(options => options.AddInterceptors(probe))
            .BuildServiceProvider();
    }
}
