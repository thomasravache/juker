using System.Globalization;

namespace Juker.Modules.Catalog.Domain;

/// <summary>A frase da conferência, no comando e no log (SPEC-0038, seção 6).</summary>
public static class CheckSummary
{
    public static string Text(CheckCount count)
    {
        ArgumentNullException.ThrowIfNull(count);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{(count.Checked == 1 ? "Conferida" : "Conferidas")} {count.Checked}: {Part(count.Left, "saiu", "saíram")}, {Part(count.Returned, "voltou", "voltaram")}, {Part(count.Changed, "mudou", "mudaram")}.");
    }

    // Só o número 1 pede singular.
    private static string Part(int songs, string one, string many) =>
        string.Create(CultureInfo.InvariantCulture, $"{songs} {(songs == 1 ? one : many)}");
}
