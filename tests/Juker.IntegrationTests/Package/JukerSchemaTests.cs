using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O banco dos testes da cópia é o do Juker inteiro: uma migration a menos nele esconderia um defeito da prova.</summary>
[Trait("Category", "Integration")]
public sealed class JukerSchemaTests
{
    [Fact]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public void Banco_dos_testes_da_copia_tem_todas_as_migrations_da_solucao()
    {
        var migrations = RealMigrations.Ids();

        migrations.Should().NotBeEmpty();
        JukerSchema.Script.Should().ContainAll(migrations);
    }
}
