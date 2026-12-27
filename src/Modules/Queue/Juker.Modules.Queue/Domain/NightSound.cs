using Juker.Modules.Venues.Contracts;

#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0039): lança NotImplementedException até a implementação

namespace Juker.Modules.Queue.Domain;

/// <summary>O silêncio e a música parada no meio de uma noite (SPEC-0039, seção 6).</summary>
public static class NightSound
{
    /// <summary>O tempo sem música entre as que soaram.</summary>
    /// <param name="songs">As que começaram na noite, em ordem de começo.</param>
    public static Silence SilenceOf(IReadOnlyList<PlayedSong> songs) => throw new NotImplementedException();

    /// <summary>A soma do tempo a mais das que demoraram além da própria duração.</summary>
    /// <param name="songs">As que começaram na noite.</param>
    /// <param name="rules">As regras do bar, que dizem se a música acabou na noite em que começou.</param>
    public static TimeSpan StalledTimeOf(IReadOnlyList<PlayedSong> songs, VenueRules rules) => throw new NotImplementedException();
}
