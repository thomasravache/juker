using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Venues.Features.SaveSettings;

internal sealed class SaveSettingsHandler(VenuesDbContext db, ILogger<SaveSettingsHandler> logger) : ICommandHandler<SaveSettingsCommand, bool>
{
    private static readonly Error Invalid = new("SETTINGS_INVALID", "Confira os campos marcados.", ErrorType.Validation);

    // Só os nomes dos campos: o que a pessoa escreveu não vai para o log.
    private static readonly Action<ILogger, Guid, Guid, string, Exception?> LogSaved = LoggerMessage.Define<Guid, Guid, string>(
        LogLevel.Information, new EventId(1, nameof(LogSaved)), "Ajustes salvos no bar {VenueId} por {StaffId}. Mudou: {Fields}");

    public async Task<Result<bool>> Handle(SaveSettingsCommand command, CancellationToken ct)
    {
        // O Postgres não guarda o caractere nulo.
        var settings = command.Settings with { Name = command.Settings.Name.Replace('\0', ' ').Trim() };
        var errors = settings.FindErrors();
        if (errors.Count > 0)
        {
            return Result<bool>.Failure(Invalid with { Details = errors });
        }

        var changed = await SaveAsync(command.Staff.Venue, settings, ct).ConfigureAwait(false);
        LogSaved(
            logger, command.Staff.Venue.Value, command.Staff.StaffId, changed.Count == 0 ? "nada" : string.Join(", ", changed), null);
        return Result<bool>.Success(changed.Count > 0);
    }

    private async Task<IReadOnlyList<string>> SaveAsync(VenueId id, VenueSettings settings, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForOtherCommandsAsync(ct).ConfigureAwait(false);

            var venue = await db.Venues.SingleAsync(venue => venue.Id == id, ct).ConfigureAwait(false);
            var changed = FindChanged(venue, settings);
            venue.Apply(new VenueChanges
            {
                Name = settings.Name,
                Comandas = new ComandaRange(settings.ComandaMin, settings.ComandaMax),
                MaxPending = settings.MaxPendingPerComanda,
                MaxVideoDuration = TimeSpan.FromMinutes(settings.MaxVideoMinutes),
                RepeatWindow = TimeSpan.FromMinutes(settings.RepeatMinutes),
                VotesToRemove = settings.VotesToRemove,
                ExternalSearches = settings.ExternalSearchesPerComanda,
                Karaoke = settings.Karaoke,
                Genres = settings.Genres,
                ExternalSongsOfAnyGenre = settings.ExternalSongsOfAnyGenre,
            });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return changed;
        }
    }

    private static List<string> FindChanged(Venue venue, VenueSettings settings)
    {
        var rules = venue.Rules;
        (string Field, bool Changed)[] fields =
        [
            (nameof(settings.Name), !string.Equals(venue.Name, settings.Name, StringComparison.Ordinal)),
            (nameof(settings.ComandaMin), rules.ComandaMin != settings.ComandaMin),
            (nameof(settings.ComandaMax), rules.ComandaMax != settings.ComandaMax),
            (nameof(settings.MaxPendingPerComanda), rules.MaxPendingPerComanda != settings.MaxPendingPerComanda),
            (nameof(settings.MaxVideoMinutes), rules.MaxVideoDuration != TimeSpan.FromMinutes(settings.MaxVideoMinutes)),
            (nameof(settings.RepeatMinutes), rules.RepeatWindow != TimeSpan.FromMinutes(settings.RepeatMinutes)),
            (nameof(settings.VotesToRemove), rules.VotesToRemove != settings.VotesToRemove),
            (nameof(settings.ExternalSearchesPerComanda), rules.ExternalSearchesPerComanda != settings.ExternalSearchesPerComanda),
            (nameof(settings.Karaoke), rules.Karaoke != settings.Karaoke),
            (nameof(settings.Genres), rules.Genres != settings.Genres),
            (nameof(settings.ExternalSongsOfAnyGenre), rules.ExternalSongsOfAnyGenre != settings.ExternalSongsOfAnyGenre),
        ];
        return [.. fields.Where(field => field.Changed).Select(field => field.Field)];
    }
}
