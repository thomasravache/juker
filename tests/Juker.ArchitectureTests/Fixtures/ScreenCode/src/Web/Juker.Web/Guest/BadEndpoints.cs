namespace Exemplo;

internal static class BadEndpoints
{
    public static object Title(string title) => new MarkupString(title);

    public static string Pixel => "data:image/gif;base64,R0lGODlhAQABAAAAACw=";
}
