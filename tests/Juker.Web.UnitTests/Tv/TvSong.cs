namespace Juker.Web.UnitTests.Tv;

/// <summary>Uma música e o que o player faz com o vídeo dela. Sem dizer nada, ele toca do começo ao fim.</summary>
internal sealed record TvSong(string Title)
{
    public const int Always = int.MaxValue;

    public string RequestId => $"pedido-{Title}";

    public string VideoId { get; init; } = $"video-{Title}";

    public string Artist => $"Artista de {Title}";

    /// <summary>Nula é da casa.</summary>
    public int? Comanda { get; init; } = 12;

    public double Seconds { get; init; } = 180;

    /// <summary>Propaganda antes do vídeo, em que a posição não anda.</summary>
    public double AdSeconds { get; init; }

    /// <summary>O vídeo carrega e nunca começa.</summary>
    public bool NeverStarts { get; init; }

    /// <summary>O erro que o player dá nas primeiras <see cref="ErrorLoads"/> cargas seguidas.</summary>
    public string? Error { get; init; }

    public int ErrorLoads { get; init; } = Always;

    /// <summary>O ponto em que o vídeo trava, nas primeiras <see cref="StallLoads"/> cargas seguidas.</summary>
    public double? StallsAt { get; init; }

    public int StallLoads { get; init; } = Always;

    /// <summary>Logo depois de carregar, o player repete o fim do vídeo anterior, com o endereço velho e já com o novo.</summary>
    public bool RepeatsEnd { get; init; }

    /// <summary>A primeira posição que o player dá é a do vídeo anterior.</summary>
    public bool RepeatsPosition { get; init; }

    /// <summary>Se o defeito do vídeo justifica um aviso de falha.</summary>
    public bool CanFail => NeverStarts || Error is not null || StallsAt is not null;
}
