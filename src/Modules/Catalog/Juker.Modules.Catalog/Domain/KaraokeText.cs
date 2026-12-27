namespace Juker.Modules.Catalog.Domain;

/// <summary>O texto que uma busca de karaokê manda para fora (SPEC-0017, seção 6).</summary>
public static class KaraokeText
{
    private const string Word = "karaokê";

    // A palavra como ela fica numa chave de SongSearch.KeyOf.
    private const string PlainWord = "karaoke";

    // Numa chave só há letras, números e espaços: com os dois pontos, nenhuma busca normal tem a mesma.
    private const string Mode = "karaoke:";

    /// <summary>O texto com " karaokê" no fim, a não ser que já tenha essa palavra.</summary>
    /// <param name="text">O texto que a comanda digitou, já cortado por <see cref="SongSearch.Trim"/>.</param>
    public static string Of(string text) => HasWord(SongSearch.KeyOf(text)) ? text : $"{text} {Word}";

    /// <summary>
    /// A chave do texto com a palavra, ou vazio quando não há o que buscar. A palavra entra depois do corte de
    /// <see cref="SongSearch.KeyOf"/>, e por isso não se perde num texto comprido.
    /// </summary>
    public static string KeyOf(string text)
    {
        var key = SongSearch.KeyOf(text);
        return key.Length == 0 || HasWord(key) ? key : $"{key} {PlainWord}";
    }

    /// <summary>
    /// A chave de <see cref="KeyOf"/> com a marca do modo: nunca é a de uma busca normal, nem quando o texto enviado é o mesmo.
    /// </summary>
    public static string ModeKeyOf(string text) => KeyOf(text) is { Length: > 0 } key ? Mode + key : "";

    private static bool HasWord(string key) => key.Split(' ').Contains(PlainWord, StringComparer.Ordinal);
}
