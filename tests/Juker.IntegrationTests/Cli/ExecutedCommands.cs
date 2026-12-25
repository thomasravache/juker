namespace Juker.IntegrationTests.Cli;

/// <summary>Conta quantas vezes o <see cref="DoubleCommand"/> rodou de verdade.</summary>
internal sealed class ExecutedCommands
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Add() => Interlocked.Increment(ref _count);
}
