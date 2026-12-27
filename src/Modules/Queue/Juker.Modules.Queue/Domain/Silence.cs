namespace Juker.Modules.Queue.Domain;

/// <summary>O tempo sem música de uma noite: o maior intervalo e a soma de todos.</summary>
public sealed record Silence(TimeSpan Longest, TimeSpan Total);
