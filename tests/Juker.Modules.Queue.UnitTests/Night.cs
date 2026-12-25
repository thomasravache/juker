using CsCheck;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>Uma noite gerada: até 60 passos de 1 a 8 comandas.</summary>
internal sealed record Night(int Comandas, NightStep[] Steps)
{
    private const int MaxComandas = 8;
    private const int MaxSteps = 60;

    /// <summary>Metade das noites tem o tamanho que sair; a outra metade é comprida, para a fila encher e esvaziar.</summary>
    public static Gen<Night> Any { get; } = Gen.Int[1, MaxComandas].SelectMany(comandas =>
        Gen.OneOf(StepOf(comandas).Array[0, MaxSteps], StepOf(comandas).Array[MaxSteps]).Select(steps => new Night(comandas, steps)));

    public override string ToString() => $"{Comandas} comandas: {string.Join("; ", Steps.Select(step => step.ToString()))}";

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
}
