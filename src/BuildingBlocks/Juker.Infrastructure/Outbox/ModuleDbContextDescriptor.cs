namespace Juker.Infrastructure.Outbox;

internal sealed record ModuleDbContextDescriptor(Type DbContextType, bool UsesOutbox);
