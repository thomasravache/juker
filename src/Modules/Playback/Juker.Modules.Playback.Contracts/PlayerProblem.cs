namespace Juker.Modules.Playback.Contracts;

/// <summary>Por que a TV não toca.</summary>
public enum PlayerProblem
{
    /// <summary>O navegador da TV bloqueou o som.</summary>
    SoundBlocked,
    /// <summary>O player do YouTube não abriu.</summary>
    PlayerNotReady,
    /// <summary>A música está parada há 30 segundos ou mais, sem ninguém ter pausado.</summary>
    NotAdvancing,
    /// <summary>As últimas músicas falharam; a TV tenta de novo a cada 30 segundos.</summary>
    VideosFailing,
}
