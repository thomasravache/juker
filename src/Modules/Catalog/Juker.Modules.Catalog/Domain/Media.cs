using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Uma música do catálogo, que é um só para todos os bares.</summary>
internal sealed class Media
{
    public const int MaxTextLength = 200;

    private Media()
    {
    }

    public Media(Guid id, string externalId)
    {
        Id = id;
        ExternalId = externalId;
    }

    public Guid Id { get; private set; }

    /// <summary>O código do vídeo no fornecedor. Não há duas músicas com o mesmo.</summary>
    public string ExternalId { get; private set; } = null!;

    public string Title { get; private set; } = null!;

    public string Artist { get; private set; } = null!;

    public MediaKind Kind { get; private set; }

    public TimeSpan Duration { get; private set; }

    /// <summary>Falso quando o vídeo não toca mais em bar nenhum.</summary>
    public bool Available { get; private set; }

    /// <summary>A hora da última importação.</summary>
    public DateTimeOffset ImportedAt { get; private set; }

    /// <summary>Recebe os dados da planilha e volta a tocar, se estava fora do ar.</summary>
    public void Import(string title, string artist, MediaKind kind, TimeSpan duration, DateTimeOffset now)
    {
        Title = title;
        Artist = artist;
        Kind = kind;
        Duration = duration;
        Available = true;
        ImportedAt = now;
    }
}
