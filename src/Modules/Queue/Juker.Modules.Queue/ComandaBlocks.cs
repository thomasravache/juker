using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Features.BlockComanda;
using Juker.Modules.Queue.Features.FindComandaBlock;
using Juker.Modules.Queue.Features.ListComandaBlocks;
using Juker.Modules.Queue.Features.UnblockComanda;
using Juker.SharedKernel;

namespace Juker.Modules.Queue;

/// <summary>O <see cref="IComandaBlocks"/> do painel e da entrada do cliente.</summary>
internal sealed class ComandaBlocks(
    TenantScope tenant,
    ICommandHandler<BlockComandaCommand, int> block,
    ICommandHandler<UnblockComandaCommand, bool> unblock,
    IQueryHandler<FindComandaBlockQuery, bool> find,
    IQueryHandler<ListComandaBlocksQuery, IReadOnlyList<int>> list) : IComandaBlocks
{
    public Task<Result> BlockAsync(VenueId venue, int comanda, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return block.Handle(new BlockComandaCommand(venue, comanda), cancellationToken).WithoutValueAsync();
    }

    public Task UnblockAsync(VenueId venue, int comanda, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return unblock.Handle(new UnblockComandaCommand(venue, comanda), cancellationToken);
    }

    public async Task<bool> IsBlockedAsync(VenueId venue, int comanda, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await find.Handle(new FindComandaBlockQuery(venue, comanda), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<IReadOnlyList<int>> ListAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await list.Handle(new ListComandaBlocksQuery(venue), cancellationToken).ConfigureAwait(false)).Value;
    }
}
