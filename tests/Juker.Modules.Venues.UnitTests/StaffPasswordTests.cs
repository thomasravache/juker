using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Venues.Domain;
using Xunit;

namespace Juker.Modules.Venues.UnitTests;

[Trait("Category", "Unit")]
public sealed class StaffPasswordTests
{
    private const string Symbols = "abcdefghjkmnpqrstuvwxyz23456789";
    private const int Length = 16;

    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 200;

    [Fact]
    [Trait("Spec", "SPEC-0011:UT-02")]
    public void Mil_senhas_geradas_tem_o_formato_do_contrato_e_nenhuma_se_repete()
    {
        // Quando mil senhas são geradas
        var passwords = Enumerable.Range(0, 1_000).Select(_ => StaffPassword.Generate()).ToList();

        // Então todas têm quatro grupos de 4, só com os 31 símbolos
        passwords.Should().AllSatisfy(password =>
        {
            var groups = password.Split('-');
            groups.Should().HaveCount(4);
            groups.Should().AllSatisfy(group =>
            {
                group.Should().HaveLength(4);
                group.Should().Match(text => text.All(Symbols.Contains), "só entram os símbolos do contrato");
            });
        });

        // E nenhuma se repete, e os 31 símbolos aparecem: em 16 mil sorteios, faltar um é sinal de que ele não entra
        passwords.Should().OnlyHaveUniqueItems();
        passwords.SelectMany(password => password).Where(symbol => symbol != '-').Distinct().Order().Should().Equal(Symbols.Order());
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:UT-03")]
    public void A_senha_vale_escrita_de_qualquer_jeito_e_deixa_de_valer_com_um_simbolo_errado()
    {
        PasswordCases.Array[Cases].Sample(
            cases =>
            {
                foreach (var (symbols, wrong, extra, extraAt, writing) in cases)
                {
                    // Dado o formato de comparação de uma senha como ela é mostrada
                    var shown = string.Join('-', symbols.Chunk(4).Select(group => new string(group)));
                    var expected = StaffPassword.Normalize(shown);

                    // Então ela dá o mesmo texto com maiúsculas, hífens e espaços em qualquer lugar
                    var typed = Write(symbols, writing);
                    StaffPassword.Normalize(typed).Should().Be(expected, "\"{0}\" é a senha {1}", typed, shown);

                    // E dá outro texto com um símbolo trocado ou a menos, em cada posição, ou com um a mais
                    for (var position = 0; position < Length; position++)
                    {
                        Differs([.. symbols[..position], wrong[position], .. symbols[(position + 1)..]]);
                        Differs([.. symbols[..position], .. symbols[(position + 1)..]]);
                    }

                    Differs([.. symbols[..extraAt], extra, .. symbols[extraAt..]]);

                    void Differs(char[] other)
                    {
                        var mistyped = Write(other, writing);
                        StaffPassword.Normalize(mistyped).Should().NotBe(expected, "\"{0}\" não é a senha {1}", mistyped, shown);
                    }
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: cases => $"{cases.Length} casos");
    }

    private static Gen<(char[] Symbols, char[] Wrong, char Extra, int ExtraAt, Writing Writing)> PasswordCases { get; } =
        from symbols in Gen.Int[0, Symbols.Length - 1].Array[Length]
        from steps in Gen.Int[1, Symbols.Length - 1].Array[Length]
        from extra in Gen.Int[0, Symbols.Length - 1]
        from extraAt in Gen.Int[0, Length]
        from upper in Gen.Bool.Array[Length + 1]
        from separators in Gen.Select(Gen.OneOf('-', ' '), Gen.Int[0, Length + 10]).Array[0, 10]
        select (
            symbols.Select(index => Symbols[index]).ToArray(),
            symbols.Zip(steps, (index, step) => Symbols[(index + step) % Symbols.Length]).ToArray(), // sempre outro símbolo
            Symbols[extra],
            extraAt,
            new Writing(upper, separators));

    /// <summary>Escreve os símbolos como alguém digitaria: cada letra maiúscula ou não, com hífens e espaços no meio.</summary>
    private static string Write(char[] symbols, Writing writing)
    {
        var text = symbols.Select((symbol, index) => writing.Upper[index] ? char.ToUpperInvariant(symbol) : symbol).ToList();
        foreach (var (separator, at) in writing.Separators)
        {
            text.Insert(Math.Min(at, text.Count), separator);
        }

        return new string([.. text]);
    }

    private sealed record Writing(bool[] Upper, (char Separator, int At)[] Separators);
}
