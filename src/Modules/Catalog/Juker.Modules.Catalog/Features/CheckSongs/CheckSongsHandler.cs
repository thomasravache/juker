using Juker.Infrastructure;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Catalog.Features.CheckSongs;

internal sealed class CheckSongsHandler(CatalogDbContext db, IVideoCheck videos, TimeProvider time, ILogger<CheckSongsHandler> logger)
    : ICommandHandler<CheckSongsCommand, CheckCount>
{
    // Só o que deu certo: o aviso da falha, com o texto dela, já sai do registro de todo comando.
    private static readonly Action<ILogger, string, Exception?> LogChecked =
        LoggerMessage.Define<string>(LogLevel.Information, new EventId(1, nameof(LogChecked)), "{Summary}");

    public async Task<Result<CheckCount>> Handle(CheckSongsCommand command, CancellationToken ct)
    {
        if (videos.SetupError is { } missing)
        {
            return Result<CheckCount>.Failure(missing);
        }

        var songs = await db.Media
            .AsNoTracking()
            .Where(media => !media.IsExternal)
            .Select(media => media.ToCheck())
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var calls = command.OnlyDue ? CheckTurn.Daily(songs, time.GetUtcNow()) : CheckTurn.Everything(songs);

        var total = CheckCount.Zero;
        foreach (var asked in calls)
        {
            // Sem transação aberta: ninguém espera a trava das músicas enquanto o fornecedor não responde.
            var answer = await videos.ReadAsync(asked.Select(song => song.ExternalId), ct).ConfigureAwait(false);
            if (answer.IsFailure)
            {
                return Result<CheckCount>.Failure(answer.Error!);
            }

            total = total.Add(await SaveAsync(asked, answer.Value, ct).ConfigureAwait(false));
        }

        LogChecked(logger, CheckSummary.Text(total), null);
        return Result<CheckCount>.Success(total);
    }

    /// <summary>Grava o grupo e devolve a conta dele.</summary>
    /// <remarks>
    /// Só muda a música que ainda está como foi lida. A que uma importação, a TV ou outra conferência mudou nesse meio-tempo
    /// tem dados mais novos que a resposta, e fica para a vez seguinte.
    /// </remarks>
    private async Task<CheckCount> SaveAsync(IReadOnlyList<CheckedSong> asked, IReadOnlyList<ListedVideo> answer, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // A TV não espera esta vez, e nem precisa: o EF só grava as colunas que mudaram, e a falha dela não se perde.
            await db.WaitForOtherImportsAsync(ct).ConfigureAwait(false);
            var codes = asked.Select(song => song.ExternalId).ToList();
            var current = await db.Media
                .Where(media => !media.IsExternal && codes.Contains(media.ExternalId))
                .ToDictionaryAsync(media => media.ExternalId, StringComparer.Ordinal, ct)
                .ConfigureAwait(false);

            var unchanged = asked.Where(song => current.GetValueOrDefault(song.ExternalId)?.ToCheck() == song).ToList();
            var group = SongCheck.Apply(unchanged, answer, time.GetUtcNow());
            foreach (var song in group.Songs)
            {
                current[song.ExternalId].Check(song);
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);

            // Os grupos seguintes não precisam olhar de novo para as músicas deste.
            db.ChangeTracker.Clear();
            return group.Count;
        }
    }
}
