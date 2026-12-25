using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Sessions.Domain;
using Xunit;

namespace Juker.Modules.Sessions.UnitTests;

[Trait("Category", "Unit")]
public sealed class ComandaSwitchTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 1_000;

    [Fact]
    [Trait("Spec", "SPEC-0013:UT-04")]
    public void Um_aparelho_tem_no_maximo_dois_numeros_por_noite_e_o_ultimo_aceito_sempre_entra()
    {
        var corrected = 0;
        var refused = 0;

        // Dado noites com 1 a 30 pedidos, de comandas de 1 a 5
        Gen.Int[1, 5].Array[1, 30].Array[Cases].Sample(
            nights =>
            {
                foreach (var requests in nights)
                {
                    // Quando cada pedido passa pela regra
                    var accepted = new List<int>();
                    foreach (var comanda in requests)
                    {
                        if (ComandaSwitch.Allows(accepted, comanda))
                        {
                            accepted.Add(comanda);
                        }
                        else
                        {
                            refused++;
                        }

                        // Então o primeiro número entra, e o último aceito continua entrando
                        accepted.Should().NotBeEmpty("o primeiro pedido da noite é sempre aceito: {0}", string.Join(", ", requests));
                        ComandaSwitch.Allows(accepted, accepted[^1])
                            .Should().BeTrue("{0} foi o último aceito em {1}", accepted[^1], string.Join(", ", requests));
                    }

                    // E a noite acaba com no máximo dois números diferentes
                    var numbers = accepted.Distinct().Count();
                    numbers.Should().BeLessThanOrEqualTo(2, "pedidos: {0}", string.Join(", ", requests));
                    corrected += numbers - 1;
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: nights => $"{nights.Length} noites");

        // E os casos passaram pela correção e pela recusa: sem isso, a propriedade valeria à toa
        corrected.Should().BePositive();
        refused.Should().BePositive();
    }
}
