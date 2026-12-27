namespace Juker.Modules.Queue.Contracts;

/// <summary>Uma música e quantas vezes ela foi pedida na noite.</summary>
public sealed record RequestedSong(string Title, string Artist, int Requests);
