using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>A opção <c>--karaoke</c> do comando <c>venue</c> (SPEC-0055, seção 6).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0055:IT-01")]
public sealed class KaraokeOptionTests(PostgresFixture db)
{
    private const string Line = "  Modo karaokê: ";

    [Fact]
    public async Task Karaoke_nasce_ligado_e_o_comando_o_desliga_e_liga_sem_mudar_outra_regra_nem_outro_bar()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado dois bares criados sem a opção
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        var before = await factory.GetRulesAsync(rock.Id);
        before.Karaoke.Should().BeTrue();
        var other = await factory.GetRulesAsync(samba.Id);

        // Quando o comando troca o karaokê do rock, então a resposta e a leitura seguinte já dizem, e o resto fica como estava
        foreach (var (text, karaoke) in new[] { ("nao", false), ("sim", true), ("não", false), ("SIM", true) })
        {
            var output = await factory.RunOkAsync("venue", "--slug", "rock", "--karaoke", text);

            KaraokeRuleOf(output).Should().Be($"{Line}{(karaoke ? "ligado" : "desligado")}", "a opção foi {0}", text);
            (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { Karaoke = karaoke });
        }

        (await factory.GetRulesAsync(samba.Id)).Should().Be(other);
    }

    [Fact]
    public async Task Outro_valor_e_recusado_sem_mudar_nada_e_mudar_outra_regra_nao_liga_de_novo()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.RunOkAsync("venue", "--slug", "rock", "--karaoke", "nao");
        var before = await factory.GetRulesAsync(rock.Id);

        (await factory.RunRefusedAsync("venue", "--slug", "rock", "--comandas", "1-400", "--karaoke", "talvez"))
            .Should().Be("--karaoke aceita sim ou nao.");
        (await factory.GetRulesAsync(rock.Id)).Should().Be(before);

        // E o comando sem a opção deixa o karaokê como está
        KaraokeRuleOf(await factory.RunOkAsync("venue", "--slug", "rock", "--comandas", "1-400")).Should().Be($"{Line}desligado");
        (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { ComandaMax = 400 });
    }

    [Fact]
    public async Task Bar_criado_ja_sem_karaoke_fica_sem()
    {
        await using var factory = new JukerApiFactory(db);

        // Falso é também o valor de quem não disse nada: o padrão do banco não pode tomar o lugar dele
        var output = await factory.RunOkAsync("venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "1-300", "--karaoke", "nao");

        KaraokeRuleOf(output).Should().Be($"{Line}desligado");
        (await factory.GetRulesAsync((await factory.FindVenueAsync("rock"))!.Id)).Karaoke.Should().BeFalse();
    }

    private static string KaraokeRuleOf(string output) =>
        output.Split('\n').Should().ContainSingle(line => line.StartsWith(Line, StringComparison.Ordinal)).Subject;
}
