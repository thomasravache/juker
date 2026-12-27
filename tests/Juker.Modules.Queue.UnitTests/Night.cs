using CsCheck;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>Uma noite gerada: até 60 passos de 1 a 8 comandas.</summary>
internal sealed record Night(int Comandas, NightStep[] Steps)
{
    /// <summary>O maior saldo, a favor ou contra.</summary>
    public const int MaxScore = 20;

    private const int MaxComandas = 8;
    private const int MaxSteps = 60;

    /// <summary>Sem voto nem bloqueio.</summary>
    public static Gen<Night> Any { get; } = Of(StepOf);

    /// <summary>As mesmas noites, com bloqueios e com saldos que mudam entre os passos.</summary>
    public static Gen<Night> WithVotes { get; } = Of(VotingStepOf);

    public override string ToString() => $"{Comandas} comandas: {string.Join("; ", Steps.Select(step => step.ToString()))}";

    // Metade das noites tem o tamanho que sair; a outra metade é comprida, para a fila encher e esvaziar.
    private static Gen<Night> Of(Func<int, Gen<NightStep>> stepOf) => Gen.Int[1, MaxComandas].SelectMany(comandas =>
        Gen.OneOf(stepOf(comandas).Array[0, MaxSteps], stepOf(comandas).Array[MaxSteps]).Select(steps => new Night(comandas, steps)));

    // Em um terço dos passos o relógio não anda, e o passo cai no mesmo instante do anterior.
    private static Gen<NightStep> StepOf(int comandas) => Gen.Select(
        Gen.Frequency(
            (5, Gen.Const(NightAction.Request)),
            (1, Gen.Const(NightAction.Leave)),
            (4, Gen.Const(NightAction.Next)),
            (1, Gen.Const(NightAction.Finish))),
        Gen.Int[1, comandas],
        Gen.Frequency((3, Gen.Const(NightEnd.Played)), (1, Gen.Const(NightEnd.Skipped)), (1, Gen.Const(NightEnd.Failed))),
        Gen.Int[0, 2],
        (action, comanda, end, minutes) => new NightStep(action, comanda, end, minutes));

    // Um terço dos passos é voto ou bloqueio. Metade dos saldos é pequena, para haver empate.
    private static Gen<NightStep> VotingStepOf(int comandas) => Gen.Select(
        Gen.Frequency(
            (11, StepOf(comandas)),
            (5, StepOf(comandas).Select(step => step with { Action = NightAction.Vote })),
            (1, StepOf(comandas).Select(step => step with { Action = NightAction.Block }))),
        Gen.Int[0, 2],
        Gen.OneOf(Gen.Int[-1, 1], Gen.Int[-MaxScore, MaxScore]),
        (step, place, score) => step with { Place = place, Score = score });
}
