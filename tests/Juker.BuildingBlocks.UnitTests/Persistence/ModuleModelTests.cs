using AwesomeAssertions;
using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

[Trait("Category", "Unit")]
public sealed class ModuleModelTests
{
    // Só monta o modelo: nenhum servidor responde neste host.
    private const string PlaceholderConnectionString = "Host=juker-placeholder.invalid;Database=juker_unit;Timeout=1";

    [Fact]
    [Trait("Spec", "SPEC-0033:UT-03")]
    public async Task Nomes_no_banco_saem_em_snake_case_sem_sublinhado_dobrado()
    {
        // Dado um módulo com Settings.MaxQueue na mesma tabela e um índice sobre VenueId
        await using var context = new NamingDbContext(Options<NamingDbContext>(), new FixedTenantContext(null));

        // Quando os nomes do banco são lidos
        var tables = context.Model.GetRelationalModel().Tables.ToList();
        var items = tables.Should().ContainSingle(table => table.Name == "items").Subject;

        // Então as colunas saem em snake_case
        items.Columns.Select(column => column.Name).Should().BeEquivalentTo("id", "venue_id", "settings_max_queue");

        // E nenhum nome do modelo tem sublinhado dobrado, inclusive o do índice
        items.Indexes.Should().ContainSingle();
        string[] names =
        [
            .. tables.Select(table => table.Name),
            .. tables.SelectMany(table => table.Columns).Select(column => column.Name),
            .. tables.SelectMany(table => table.Indexes).Select(index => index.Name),
            .. tables.SelectMany(table => table.UniqueConstraints).Select(constraint => constraint.Name),
        ];
        names.Should().NotContain(name => name.Contains("__", StringComparison.Ordinal));
        names.Should().OnlyContain(name => string.Equals(name, name.ToLowerInvariant(), StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:UT-03")]
    public async Task Filtro_do_modulo_sem_nome_em_entidade_de_bar_derruba_a_montagem_do_modelo()
    {
        // Dado um módulo com um filtro sem nome numa entidade de bar
        await using var context = new UnnamedFilterDbContext(Options<UnnamedFilterDbContext>(), new FixedTenantContext(null));

        // Quando o modelo é montado, então falha em vez de apagar um dos filtros
        var build = () => context.Model;
        build.Should().Throw<InvalidOperationException>();
    }

    private static DbContextOptions<TContext> Options<TContext>()
        where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseNpgsql(PlaceholderConnectionString).Options;
}
