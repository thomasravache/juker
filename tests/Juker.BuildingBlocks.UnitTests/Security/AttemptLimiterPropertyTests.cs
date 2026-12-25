using AwesomeAssertions;
using CsCheck;
using Juker.Infrastructure.Security;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Security;

[Trait("Category", "Unit")]
public sealed class AttemptLimiterPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 1_000;

    private enum Action
    {
        Reserve,
        Release,
        Advance,
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:UT-05")]
    public void Nunca_ha_mais_reservas_do_que_o_limite_nem_recusa_abaixo_dele()
    {
        // Dado regras e sequências de passos quaisquer
        Scenarios.Array[Cases].Sample(
            scenarios =>
            {
                foreach (var scenario in scenarios)
                {
                    Check(scenario);
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: scenarios => $"{scenarios.Length} casos");
    }

    private static Gen<Scenario> Scenarios { get; } =
        from limit in Gen.Int[1, 10]
        from seconds in Gen.Int[1, 60]
        let window = TimeSpan.FromSeconds(seconds)
        from steps in Steps(window).Array[0, 200]
        select new Scenario(new AttemptRule("propriedade", limit, window), steps);

    // Reservar vem mais vezes, para o limite ser atingido até quando ele é 10.
    private static Gen<Step> Steps(TimeSpan window)
    {
        var key = Gen.OneOf("A", "B");
        return Gen.Frequency(
            (7, key.Select(k => new Step(Action.Reserve, k, TimeSpan.Zero))),
            (2, key.Select(k => new Step(Action.Release, k, TimeSpan.Zero))),
            (2, Advances(window).Select(by => new Step(Action.Advance, string.Empty, by))));
    }

    // De 0 a 2 janelas, com um passo curto e os saltos colados no fim da janela.
    private static Gen<TimeSpan> Advances(TimeSpan window) => Gen.OneOf(
        Gen.Long[0, 2 * window.Ticks].Select(TimeSpan.FromTicks),
        Gen.Long[0, window.Ticks / 5].Select(TimeSpan.FromTicks),
        Gen.Long[-1, 1].Select(ticks => window + TimeSpan.FromTicks(ticks)));

    private static void Check(Scenario scenario)
    {
        var (rule, steps) = scenario;
        var time = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var limiter = new AttemptLimiter(time);

        // A versão simples: os horários das reservas aceitas e não devolvidas de cada chave, sem jogar nenhum fora
        var kept = new Dictionary<string, List<DateTimeOffset>>(StringComparer.Ordinal) { ["A"] = [], ["B"] = [] };
        for (var i = 0; i < steps.Length; i++)
        {
            var (action, key, by) = steps[i];
            switch (action)
            {
                case Action.Advance:
                    time.Advance(by);
                    break;

                case Action.Release:
                    limiter.Release(rule, key);
                    if (kept[key].Count > 0)
                    {
                        kept[key].RemoveAt(kept[key].Count - 1);
                    }

                    break;

                default:
                    var now = time.GetUtcNow();
                    var valid = kept[key].Count(reservedAt => reservedAt + rule.Window > now);
                    var accepted = limiter.TryReserve(rule, key);

                    // Aceita só abaixo do limite, e abaixo dele sempre
                    accepted.Should().Be(valid < rule.Limit, "passo {0} de {1}, com {2} reservas valendo", i, scenario, valid);
                    if (accepted)
                    {
                        kept[key].Add(now);
                    }

                    break;
            }
        }
    }

    private sealed record Step(Action Action, string Key, TimeSpan By);

    private sealed record Scenario(AttemptRule Rule, Step[] Steps)
    {
        public override string ToString() => $"{Rule}: {string.Join(", ", Steps.Select(step => $"{step.Action} {step.Key}{step.By}"))}";
    }
}
