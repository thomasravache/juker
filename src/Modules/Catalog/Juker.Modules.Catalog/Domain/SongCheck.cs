using System.Globalization;

namespace Juker.Modules.Catalog.Domain;

/// <summary>O que a resposta do fornecedor muda em cada música conferida (SPEC-0038, seção 6).</summary>
public static class SongCheck
{
    // Com tantas falhas na TV, só outra importação traz a música de volta.
    private const int TooManyTvFailures = 2;

    /// <summary>
    /// As músicas como ficam depois da resposta, menos as que não dá para conferir: a do vídeo ilegível e, na resposta que não
    /// serve, todas. Essas ficam como estavam e fora da conta.
    /// </summary>
    /// <param name="songs">Todas as músicas pedidas nesta chamada: é por elas que se sabe se a resposta serve.</param>
    /// <param name="isCurrent">Se a música ainda está como foi pedida. A que não está também fica de fora.</param>
    public static CheckedGroup Apply(
        IReadOnlyCollection<CheckedSong> songs, CheckAnswer answer, DateTimeOffset now, Func<CheckedSong, bool>? isCurrent = null)
    {
        ArgumentNullException.ThrowIfNull(songs);
        ArgumentNullException.ThrowIfNull(answer);

        var ours = answer.For(songs.Select(song => song.ExternalId));
        var checkable = songs.Where(song => ours.IsUsable
            && !ours.Unreadable.Contains(song.ExternalId, StringComparer.Ordinal)
            && isCurrent?.Invoke(song) != false);
        return Apply([.. checkable], ours.Videos, now);
    }

    /// <summary>As músicas como ficam depois da resposta. Vídeo que ninguém pediu é ignorado, e o que não veio saiu do ar.</summary>
    /// <param name="songs">As músicas pedidas nesta chamada.</param>
    /// <param name="answer">Os vídeos da resposta, em qualquer ordem.</param>
    public static CheckedGroup Apply(IReadOnlyCollection<CheckedSong> songs, IReadOnlyCollection<ListedVideo> answer, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(songs);
        ArgumentNullException.ThrowIfNull(answer);

        var videos = answer.DistinctBy(video => video.Id, StringComparer.Ordinal).ToDictionary(video => video.Id, StringComparer.Ordinal);
        var pairs = songs.Select(song => (Before: song, After: Check(song, videos.GetValueOrDefault(song.ExternalId), now))).ToList();
        return new CheckedGroup(
            [.. pairs.Select(pair => pair.After)],
            new CheckCount(
                Checked: pairs.Count,
                Left: pairs.Count(pair => pair.Before.Available && !pair.After.Available),
                Returned: pairs.Count(pair => !pair.Before.Available && pair.After.Available),
                Changed: pairs.Count(pair => pair.Before.Available == pair.After.Available && HasOtherData(pair.Before, pair.After))));
    }

    private static CheckedSong Check(CheckedSong song, ListedVideo? video, DateTimeOffset now)
    {
        if (video is null)
        {
            return song with { Available = false, CheckedAt = now };
        }

        // O corte vem antes de guardar: o último texto inteiro nunca seria igual ao mostrado, e pareceria correção.
        var title = Cut(video.Title);
        var channel = Cut(video.Channel);
        return song with
        {
            Title = Follow(song.Title, song.LastTitle, title),
            Artist = Follow(song.Artist, song.LastChannel, channel),

            // Transmissão que não acabou vem sem duração ou com zero, e música importada sem duração sumiria das leituras.
            Duration = video.Duration > TimeSpan.Zero ? video.Duration.Value : song.Duration,
            Available = ExternalFilter.Allows(video) && (song.Available || song.TvFailures < TooManyTvFailures),
            CheckedAt = now,
            LastTitle = title,
            LastChannel = channel,
        };
    }

    // O que cabe no banco, em símbolos inteiros: um emoji pode ocupar várias posições do texto.
    private static string Cut(string text)
    {
        if (text.Length <= Media.MaxTextLength)
        {
            return text;
        }

        var end = 0;
        while (end + StringInfo.GetNextTextElementLength(text, end) is var next && next <= Media.MaxTextLength)
        {
            end = next;
        }

        if (end > 0)
        {
            return text[..end];
        }

        // O primeiro símbolo sozinho não cabe: ele se parte, mas nunca no meio de um par substituto, que o banco recusa.
        return text[..(char.IsHighSurrogate(text[Media.MaxTextLength - 1]) ? Media.MaxTextLength - 1 : Media.MaxTextLength)];
    }

    // Texto diferente do último que o fornecedor deu foi corrigido por uma pessoa. Sem último, o mostrado fica: ou é igual ao
    // de agora, ou é correção.
    private static string Follow(string shown, string? last, string provided) =>
        string.Equals(shown, last, StringComparison.Ordinal) ? provided : shown;

    private static bool HasOtherData(CheckedSong before, CheckedSong after) =>
        (before.Title, before.Artist, before.Duration) != (after.Title, after.Artist, after.Duration);
}
