using Juker.SharedKernel;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Entidade que levanta um evento num módulo sem outbox.</summary>
public sealed class Note : Entity<Guid>
{
    private Note()
    {
    }

    public Note(Guid id)
        : base(id)
    {
        Raise(new NoteRaised(Guid.NewGuid(), new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero)));
    }
}
