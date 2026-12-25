namespace Juker.Modules.Queue.UnitTests;

/// <summary>Um pedido da noite gerada, numerado na ordem de chegada.</summary>
internal sealed record NightRequest(int Number, int Comanda, DateTimeOffset At);
