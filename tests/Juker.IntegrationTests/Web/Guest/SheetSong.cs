namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Uma linha da planilha do catálogo.</summary>
internal sealed record SheetSong(
    string Title, string Duration = "3:00", bool House = false, string Kind = "clipe", string Artist = GuestSite.Artist);
