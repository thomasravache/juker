namespace Juker.Modules.Queue.Domain;

/// <summary>Uma comanda e um instante: o começo de uma música dela ou a hora de um pedido.</summary>
public sealed record ComandaMoment(int Comanda, DateTimeOffset At);
