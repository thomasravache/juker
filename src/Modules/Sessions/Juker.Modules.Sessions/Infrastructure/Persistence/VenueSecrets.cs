using Juker.Modules.Sessions.Domain;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Infrastructure.Persistence;

/// <summary>O segredo em vigor de cada bar, sorteado na primeira vez que alguém precisa dele.</summary>
internal sealed class VenueSecrets(SessionsDbContext db)
{
    /// <param name="venue">O bar da requisição.</param>
    /// <param name="ct">Cancela a leitura.</param>
    public async Task<byte[]> GetAsync(VenueId venue, CancellationToken ct) =>
        await db.ReadSecretAsync(ct).ConfigureAwait(false) ?? await CreateAsync(venue, ct).ConfigureAwait(false);

    private async Task<byte[]> CreateAsync(VenueId venue, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForTurnAsync(venue, ct).ConfigureAwait(false);

            // Outra leitura pode ter sorteado o segredo enquanto esta esperava.
            if (await db.ReadSecretAsync(ct).ConfigureAwait(false) is { } existing)
            {
                return existing;
            }

            var secret = new VenueSecret(venue);
            db.Secrets.Add(secret);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return secret.Value;
        }
    }
}
