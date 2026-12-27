namespace Juker.Infrastructure.Telemetry;

/// <summary>Os avisos de um bar na noite de agora: do primeiro até a volta, cada texto sai uma vez.</summary>
/// <param name="firstReadAt">A primeira leitura do bar, de onde se conta a TV que nunca falou.</param>
internal sealed class VenueNight(DateTimeOffset firstReadAt)
{
    private static readonly TimeSpan OfflineLimit = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromMinutes(2);

    private readonly HashSet<Alert> _sent = [];
    private DateOnly? _night;
    private bool _started;
    private DateTimeOffset? _silentSince;
    private DateTimeOffset _troubledSince;

    private enum Alert
    {
        Offline,
        VideosFailing,
        Silence,
    }

    public IReadOnlyList<string> Read(VenueReading reading)
    {
        if (reading.Night != _night)
        {
            (_night, _started, _silentSince) = (reading.Night, false, null);
            _sent.Clear();
        }

        var isFailing = reading is { Online: true, Trouble: VenueTrouble.VideosFailing };
        _started |= reading.SongNight == reading.Night || isFailing;
        if (!_started || reading.Paused)
        {
            _silentSince = null;
            return [];
        }

        var isSilent = reading.Online && (reading.SongNight is null || reading.Trouble is VenueTrouble.NoSound);
        _silentSince = isSilent ? _silentSince ?? reading.At : null;

        if (reading.Online && !isFailing && !isSilent)
        {
            return Close(reading);
        }

        List<string> texts = [];
        var offlineSince = reading.LastSeenAt ?? firstReadAt;
        if (!reading.Online && reading.AcceptingRequests && reading.At - offlineSince >= OfflineLimit && Open(Alert.Offline, offlineSince))
        {
            texts.Add($"TV do {reading.Name} sem sinal há {AlertText.Minutes(offlineSince, reading.At)} min.");
        }

        if (isFailing && Open(Alert.VideosFailing, reading.At))
        {
            texts.Add($"Os vídeos estão falhando no {reading.Name}.");
        }

        if (_silentSince is { } silentSince && reading.At - silentSince >= SilenceLimit && Open(Alert.Silence, silentSince))
        {
            texts.Add($"{reading.Name} em silêncio há {AlertText.Minutes(silentSince, reading.At)} min.");
        }

        return texts;
    }

    // Vale o começo mais antigo: um silêncio avisado depois dos vídeos falhando pode ter começado antes deles, e a volta não
    // pode dizer menos minutos que o aviso.
    private bool Open(Alert alert, DateTimeOffset since)
    {
        if (_sent.Count == 0 || since < _troubledSince)
        {
            _troubledSince = since;
        }

        return _sent.Add(alert);
    }

    private IReadOnlyList<string> Close(VenueReading reading)
    {
        if (_sent.Count == 0)
        {
            return [];
        }

        _sent.Clear();
        return [$"Voltou ao normal no {reading.Name} ({Math.Max(1, AlertText.Minutes(_troubledSince, reading.At))} min)."];
    }
}
