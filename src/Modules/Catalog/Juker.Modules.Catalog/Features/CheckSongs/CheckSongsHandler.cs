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
    private const int MaxCodesInLog = 10;

    // Só o que deu certo: o aviso da falha, com o texto dela, já sai do registro de todo comando.
    private static readonly Action<ILogger, string, Exception?> LogChecked =
        LoggerMessage.Define<string>(LogLevel.Information, new EventId(1, nameof(LogChecked)), "{Summary}");

    private static readonly Action<ILogger, int, string, Exception?> LogUnreadable = LoggerMessage.Define<int, string>(
        LogLevel.Warning,
        new EventId(2, nameof(LogUnreadable)),
        "Vídeos com dados ilegíveis na resposta do YouTube, que ficaram sem conferir: {Count}. Os primeiros: {Codes}");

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
        var unreadable = new List<string>();
        var total = await CheckAsync(calls, unreadable, ct).ConfigureAwait(false);
        if (unreadable.Count > 0)
        {
            LogUnreadable(logger, unreadable.Count, string.Join(", ", unreadable.Take(MaxCodesInLog)), null);
        }

        if (total.IsSuccess)
        {
            LogChecked(logger, CheckSummary.Text(total.Value), null);
        }

        return total;
    }

    /// <summary>Confere os grupos, um depois do outro, e junta em <paramref name="unreadable"/> os códigos que não deu para ler.</summary>
    private async Task<Result<CheckCount>> CheckAsync(
        IReadOnlyList<IReadOnlyList<CheckedSong>> calls, List<string> unreadable, CancellationToken ct)
    {
        var total = CheckCount.Zero;
        var isAnswered = calls.Count == 0;
        foreach (var asked in calls)
        {
            // Sem transação aberta: ninguém espera a trava das músicas enquanto o fornecedor não responde.
            var codes = asked.Select(song => song.ExternalId).ToList();
            var read = await videos.ReadAsync(codes, ct).ConfigureAwait(false);
            if (read.IsFailure)
            {
                return Result<CheckCount>.Failure(read.Error!);
            }

            var answer = read.Value.For(codes);

            // Só os códigos que nós pedimos vão para o log.
            unreadable.AddRange(codes.Intersect(answer.Unreadable, StringComparer.Ordinal));
            isAnswered |= answer.IsUsable;
            total = total.Add(await SaveAsync(asked, answer, ct).ConfigureAwait(false));
        }

        return isAnswered ? Result<CheckCount>.Success(total) : Result<CheckCount>.Failure(videos.NoAnswer);
    }

    /// <summary>Grava o grupo e devolve a conta dele.</summary>
    /// <remarks>
    /// Só muda a música que ainda está como foi lida. A que uma importação, a TV ou outra conferência mudou nesse meio-tempo
    /// tem dados mais novos que a resposta, e fica para a vez seguinte.
    /// </remarks>
    private async Task<CheckCount> SaveAsync(IReadOnlyList<CheckedSong> asked, CheckAnswer answer, CancellationToken ct)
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

            var group = SongCheck.Apply(
                asked, answer, time.GetUtcNow(), isCurrent: song => current.GetValueOrDefault(song.ExternalId)?.ToCheck() == song);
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
