#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0020): lança NotImplementedException até a implementação
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.Domain;

/// <summary>O que o estado guardado mostra ao painel e à TV.</summary>
public static class PlayerView
{
    /// <param name="state">O que está guardado do bar.</param>
    /// <param name="connected">Se há TV com código válido.</param>
    /// <param name="playing">A música atual, segundo a fila.</param>
    /// <param name="rules">As regras do bar, que dizem quando a noite vira.</param>
    /// <param name="now">A hora da leitura.</param>
    public static PlayerStatus StatusOf(PlayerState state, bool connected, QueueItem? playing, VenueRules rules, DateTimeOffset now) =>
        throw new NotImplementedException();

    /// <summary>De que ponto a TV deve tocar a música atual.</summary>
    public static TimeSpan StartAt(PlayerState state, QueueItem playing) => throw new NotImplementedException();

    /// <summary>Segundos que faltam para a próxima tentativa, só com nada tocando e o freio esperando.</summary>
    public static int? RetryIn(PlayerState state, QueueItem? playing, DateTimeOffset now) => throw new NotImplementedException();
}
