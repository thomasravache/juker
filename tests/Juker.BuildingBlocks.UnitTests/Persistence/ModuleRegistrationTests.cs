using AwesomeAssertions;
using Juker.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

[Trait("Category", "Unit")]
public sealed class ModuleRegistrationTests
{
    [Fact]
    [Trait("Spec", "SPEC-0033:UT-04")]
    public void Construtor_que_falha_derruba_o_registro_com_a_excecao_original()
    {
        // Quando um módulo cujo construtor lança "schema faltando" é registrado
        var register = () => new ServiceCollection().AddModuleDbContext<BrokenConstructorDbContext>();

        // Então a exceção que sai é a dele, com o mesmo tipo e a mesma mensagem
        register.Should().ThrowExactly<InvalidOperationException>().WithMessage("schema faltando");
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:UT-04")]
    public void Modulo_sem_o_construtor_pedido_derruba_o_registro_com_o_nome_da_classe()
    {
        // Quando um módulo sem o construtor (opções, ITenantContext) é registrado
        var register = () => new ServiceCollection().AddModuleDbContext<MissingConstructorDbContext>();

        // Então falha dizendo qual é a classe
        register.Should().ThrowExactly<InvalidOperationException>().WithMessage($"*{nameof(MissingConstructorDbContext)}*");
    }
}
