namespace Juker.Infrastructure.Telemetry;

/// <summary>O que a TV com sinal tem de errado, do jeito que importa para os avisos.</summary>
public enum VenueTrouble
{
    /// <summary>As últimas músicas falharam.</summary>
    VideosFailing,

    /// <summary>Som bloqueado, player que não abriu ou música parada.</summary>
    NoSound,
}
