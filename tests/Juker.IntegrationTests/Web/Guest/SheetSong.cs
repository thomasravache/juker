namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Uma linha da planilha do catálogo.</summary>
/// <param name="Genre">Os gêneros dela como a planilha os escreve, <c>rock,pop</c>, ou vazio.</param>
internal sealed record SheetSong(
    string Title, string Duration = "3:00", bool House = false, string Kind = "clipe", string Artist = GuestSite.Artist, string Genre = "");
