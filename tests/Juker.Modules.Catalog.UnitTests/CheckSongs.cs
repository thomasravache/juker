using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Músicas e vídeos para a conferência diária, iguais entre si no que o teste não muda.</summary>
internal static class CheckSongs
{
    public static readonly DateTimeOffset Now = new(2030, 1, 10, 8, 15, 0, TimeSpan.Zero);

    /// <summary>Uma música que toca, conferida ontem, com os dados que o vídeo de <see cref="Video"/> tem.</summary>
    public static CheckedSong Song(string id, double hoursAgo = 24) => new()
    {
        ExternalId = id,
        Title = "Música",
        Artist = "Canal",
        Duration = TimeSpan.FromMinutes(4),
        Available = true,
        CheckedAt = Now.AddHours(-hoursAgo),
        LastTitle = "Música",
        LastChannel = "Canal",
    };

    /// <summary>Um vídeo que passa no filtro.</summary>
    public static ListedVideo Video(string id) => new()
    {
        Id = id,
        Title = "Música",
        Channel = "Canal",
        Duration = TimeSpan.FromMinutes(4),
        IsEmbeddable = true,
    };
}
