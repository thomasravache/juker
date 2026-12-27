using System.Buffers.Binary;
using Juker.Infrastructure;
using Juker.Modules.Queue.Domain;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Infrastructure.Persistence;

/// <summary>Os pedidos, os votos neles, os bloqueios de comanda e a pausa dos pedidos de cada bar (schema <c>queue</c>).</summary>
internal sealed class QueueDbContext(DbContextOptions<QueueDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, SchemaName)
{
    public const string SchemaName = "queue";

    // Número qualquer, sempre o mesmo e só da fila. Com o do bar, forma uma trava de dois números, que no Postgres nunca é a
    // mesma que uma de um número só, como as de Venues, de Catalog e da atualização do banco.
    private const int VenueLockKey = 180_018;

    private static readonly string[] TenantFilter = ["Tenant"];

    public DbSet<SongRequest> Requests => Set<SongRequest>();

    public DbSet<Vote> Votes => Set<Vote>();

    public DbSet<ComandaBlock> Blocks => Set<ComandaBlock>();

    public DbSet<RequestPause> Pauses => Set<RequestPause>();

    /// <summary>Os pedidos de todos os bares, só para a limpeza diária (ADR-0022).</summary>
    public IQueryable<SongRequest> RequestsOfAllVenues => Requests.IgnoreQueryFilters(TenantFilter);

    /// <summary>Os bloqueios de todos os bares, só para a limpeza diária (ADR-0022).</summary>
    public IQueryable<ComandaBlock> BlocksOfAllVenues => Blocks.IgnoreQueryFilters(TenantFilter);

    /// <summary>Espera a vez no bar até o fim da transação: as escritas da fila acontecem uma de cada vez.</summary>
    public Task WaitForTurnAsync(VenueId venue, CancellationToken ct)
    {
        // Os 4 últimos bytes do ID, que são sorteados. Dois bares com o mesmo número só esperariam um pelo outro.
        var venueKey = BinaryPrimitives.ReadInt32LittleEndian(venue.Value.ToByteArray().AsSpan(12));
        return Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({VenueLockKey}, {venueKey})", ct);
    }

    /// <summary>O número do próximo começo. É um contador só para todos os bares; só a ordem importa.</summary>
    public Task<long> NextStartOrderAsync(CancellationToken ct) =>
        Database.SqlQuery<long>($"SELECT nextval('queue.start_order') AS \"Value\"").SingleAsync(ct);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasSequence<long>("start_order");

        modelBuilder.Entity<SongRequest>(request =>
        {
            request.HasKey(entity => entity.Id);
            request.Property(entity => entity.Id).ValueGeneratedNever();
            request.Property(entity => entity.Sequence).UseIdentityAlwaysColumn();
            request.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            request.Property(entity => entity.Kind).HasConversion<string>().HasMaxLength(20);
            request.Property(entity => entity.FinishReason).HasConversion<string>().HasMaxLength(20);

            // O texto original: o ToString() do Uri desfaz os %20 e mudaria o endereço.
            request.Property(entity => entity.Thumbnail).HasConversion(uri => uri!.OriginalString, text => new Uri(text));

            // A que toca é uma só por bar. Os outros são das perguntas que a TV, o painel e os celulares repetem.
            request.HasIndex(entity => entity.VenueId).IsUnique().HasFilter("started_at IS NOT NULL AND finished_at IS NULL");
            request.HasIndex(entity => new { entity.VenueId, entity.Night, entity.Sequence })
                .HasFilter("started_at IS NULL AND finished_at IS NULL");
            request.HasIndex(entity => new { entity.VenueId, entity.Night, entity.StartOrder }).HasFilter("start_order IS NOT NULL");
            request.HasIndex(entity => new { entity.VenueId, entity.MediaId, entity.FinishedAt }).HasFilter("start_order IS NOT NULL");
            request.HasIndex(entity => new { entity.VenueId, entity.Night, entity.Comanda, entity.FinishedAt })
                .HasFilter("finished_at IS NOT NULL");
        });

        modelBuilder.Entity<Vote>(vote =>
        {
            // O pedido vem antes na chave: é por ele que se soma o saldo. Apagar o pedido apaga os votos.
            vote.HasKey(entity => new { entity.RequestId, entity.Comanda });
            vote.HasOne<SongRequest>().WithMany().HasForeignKey(entity => entity.RequestId).OnDelete(DeleteBehavior.Cascade);
            vote.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
        });

        modelBuilder.Entity<ComandaBlock>(block =>
        {
            block.HasKey(entity => new { entity.VenueId, entity.Night, entity.Comanda });
            block.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
        });

        modelBuilder.Entity<RequestPause>(pause =>
        {
            pause.HasKey(entity => entity.VenueId);
            pause.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
        });
    }
}
