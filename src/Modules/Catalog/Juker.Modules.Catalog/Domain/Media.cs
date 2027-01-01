using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Uma música do catálogo, que é um só para todos os bares.</summary>
internal sealed class Media
{
    public const int MaxTextLength = 200;

    /// <summary>Por quanto tempo os dados da música de fora servem sem nova consulta (ADR-0024).</summary>
    public static readonly TimeSpan ExternalValidity = TimeSpan.FromDays(30);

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

    /// <summary>
    /// Os gêneros que a planilha deu (SPEC-0056). A que veio de fora nasce sem nenhum, e só a importação muda o que está aqui: a
    /// busca, o link e a conferência não mexem.
    /// </summary>
    public Genres Genres { get; private set; }

    public TimeSpan Duration { get; private set; }

    /// <summary>Falso quando o vídeo não toca mais em bar nenhum.</summary>
    public bool Available { get; private set; }

    /// <summary>
    /// Se veio de uma busca fora do catálogo ou de um link e ninguém a importou. Só quem buscou ou colou a vê, e ela vence. A que tem veto ou falha
    /// na TV fica só com a marca: sem os dados, a duração é zero e ela não existe para as leituras.
    /// </summary>
    public bool IsExternal { get; private set; }

    /// <summary>A hora da última importação ou, na de fora, da última vez que o fornecedor deu os dados.</summary>
    public DateTimeOffset ImportedAt { get; private set; }

    /// <summary>A hora em que o fornecedor deu os dados pela última vez; importar conta como conferência.</summary>
    public DateTimeOffset CheckedAt { get; private set; }

    /// <summary>O último título que o fornecedor deu à importada, ou nulo se ele ainda não respondeu desde a importação.</summary>
    public string? LastTitle { get; private set; }

    /// <summary>O último canal que o fornecedor deu à importada, ou nulo como em <see cref="LastTitle"/>.</summary>
    public string? LastChannel { get; private set; }

    /// <summary>Quantas vezes a TV a tirou do ar desde a última importação.</summary>
    public int TvFailures { get; private set; }

    /// <summary>Recebe os dados da planilha e volta a tocar, se estava fora do ar. A conferência recomeça do zero.</summary>
    /// <param name="genres">Os gêneros da linha, no lugar dos que a música tinha. Nulo, de planilha sem a coluna, não mexe neles.</param>
    public void Import(string title, string artist, MediaKind kind, TimeSpan duration, Genres? genres, DateTimeOffset now)
    {
        Title = title;
        Artist = artist;
        Kind = kind;
        Duration = duration;
        Genres = genres ?? Genres;
        Available = true;
        IsExternal = false;
        ImportedAt = now;
        CheckedAt = now;
        LastTitle = null;
        LastChannel = null;
        TvFailures = 0;
    }

    /// <summary>A música que uma busca ou um link trouxe e o banco ainda não tem.</summary>
    public static Media FromSearch(Guid id, string externalId) =>
        new(id, externalId) { Kind = MediaKind.Other, Available = true, IsExternal = true };

    /// <summary>
    /// Recebe os dados que a busca ou o link trouxe. A importada fica com os da planilha, e a que falhou na TV continua fora do ar.
    /// </summary>
    public void Refresh(string title, string channel, TimeSpan duration, DateTimeOffset now)
    {
        if (!IsExternal)
        {
            return;
        }

        Title = title;
        Artist = channel;
        Duration = duration;
        ImportedAt = now;
        CheckedAt = now;
    }

    /// <summary>A música como a conferência a vê.</summary>
    public CheckedSong ToCheck() => new()
    {
        ExternalId = ExternalId,
        Title = Title,
        Artist = Artist,
        Duration = Duration,
        Available = Available,
        TvFailures = TvFailures,
        CheckedAt = CheckedAt,
        LastTitle = LastTitle,
        LastChannel = LastChannel,
    };

    /// <summary>Fica como a conferência a deixou. Quem conta as falhas na TV é a TV.</summary>
    public void Check(CheckedSong song)
    {
        Title = song.Title;
        Artist = song.Artist;
        Duration = song.Duration;
        Available = song.Available;
        CheckedAt = song.CheckedAt;
        LastTitle = song.LastTitle;
        LastChannel = song.LastChannel;
    }
}
