namespace Juker.Modules.Queue.Contracts;

/// <summary>Como um pedido acabou.</summary>
public enum FinishReason
{
    Played,
    Skipped,
    Removed,
    Failed,
}
