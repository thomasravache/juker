using Juker.SharedKernel;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Evento levantado por <see cref="Note"/>.</summary>
public sealed record NoteRaised(Guid Id, DateTimeOffset OccurredAt) : IIntegrationEvent;
