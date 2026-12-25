using Juker.SharedKernel;

namespace Juker.Modules.Queue;

internal static class ResultExtensions
{
    /// <summary>Só se deu certo ou por que não: o valor é do caso de uso, e o contrato não o promete.</summary>
    public static async Task<Result> WithoutValueAsync<T>(this Task<Result<T>> operation) =>
        (await operation.ConfigureAwait(false)).Error is { } error ? Result.Failure(error) : Result.Success();
}
