#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0020): lança NotImplementedException até a implementação
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.Domain;

/// <summary>A regra da batida e a da pausa.</summary>
public static class PlayerRule
{
    /// <param name="beat">O que a TV contou.</param>
    /// <param name="playing">A música atual, segundo a fila.</param>
    /// <param name="state">O que ficou guardado da batida anterior.</param>
    /// <param name="rules">As regras do bar, que dizem quando a noite vira.</param>
    /// <param name="now">A hora da batida.</param>
    public static PlayerDecision Decide(Beat beat, QueueItem? playing, PlayerState state, VenueRules rules, DateTimeOffset now) =>
        throw new NotImplementedException();

    /// <summary>Pausa ou continua. Pausar de novo na mesma noite mantém a primeira hora.</summary>
    public static PlayerState SetPaused(PlayerState state, bool paused, VenueRules rules, DateTimeOffset now) =>
        throw new NotImplementedException();
}
