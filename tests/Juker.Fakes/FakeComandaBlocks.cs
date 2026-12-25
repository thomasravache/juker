using System.Collections.Concurrent;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>Comandas bloqueadas em memória. Bloquear mexe na fila pelo <see cref="IQueueModule"/> registrado.</summary>
public sealed class FakeComandaBlocks(TimeProvider time, IServiceScopeFactory scopes) : IComandaBlocks
{
    private readonly ConcurrentDictionary<(VenueId Venue, int Comanda), DateTimeOffset> _blockedAt = new();

    public async Task<Result> BlockAsync(VenueId venue, int comanda, CancellationToken cancellationToken)
    {
        var rules = await scopes.GetRulesAsync(venue, cancellationToken);
        if (!rules.AcceptsComanda(comanda))
        {
            return Result.Failure(new Error("COMANDA_OUT_OF_RANGE", "Comanda inválida.", ErrorType.Validation));
        }

        // Primeiro o bloqueio: daqui em diante não entra pedido novo dela na fila.
        _blockedAt[(venue, comanda)] = time.GetUtcNow();

        await using var scope = scopes.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IQueueModule>();
        foreach (var request in (await queue.GetAsync(venue, cancellationToken)).Next.Where(item => item.Comanda == comanda))
        {
            await queue.RemoveAsync(venue, request.RequestId, cancellationToken);
        }

        // Lida de novo: um pedido dela pode ter começado a tocar enquanto os outros saíam.
        if ((await queue.GetAsync(venue, cancellationToken)).Now is { } now && now.Comanda == comanda)
        {
            await queue.FinishAsync(venue, now.RequestId, FinishReason.Skipped, cancellationToken);
        }

        return Result.Success();
    }

    public Task UnblockAsync(VenueId venue, int comanda, CancellationToken cancellationToken)
    {
        _blockedAt.TryRemove((venue, comanda), out _);
        return Task.CompletedTask;
    }

    public async Task<bool> IsBlockedAsync(VenueId venue, int comanda, CancellationToken cancellationToken) =>
        (await ListAsync(venue, cancellationToken)).Contains(comanda);

    public async Task<IReadOnlyList<int>> ListAsync(VenueId venue, CancellationToken cancellationToken)
    {
        var rules = await scopes.GetRulesAsync(venue, cancellationToken);
        var night = rules.NightOf(time.GetUtcNow());
        return
        [
            .. _blockedAt
                .Where(block => block.Key.Venue == venue && rules.NightOf(block.Value) == night)
                .Select(block => block.Key.Comanda)
                .Order(),
        ];
    }
}
