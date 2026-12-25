namespace Juker.Infrastructure.Security;

/// <summary>Regra de limite: até <paramref name="Limit"/> reservas por chave a cada <paramref name="Window"/>.</summary>
/// <param name="Name">Nome único no Juker inteiro: regras com nomes diferentes não se misturam.</param>
/// <param name="Limit">Quantas reservas valem ao mesmo tempo.</param>
/// <param name="Window">Por quanto tempo cada reserva vale, a partir da chegada.</param>
public sealed record AttemptRule(string Name, int Limit, TimeSpan Window);
