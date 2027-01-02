namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>A trava que todo arquivo do balde ganha ao chegar.</summary>
/// <param name="Mode"><c>compliance</c> ou <c>governance</c>.</param>
/// <param name="Unit"><c>days</c> ou <c>years</c>.</param>
internal sealed record B2Retention(string Mode, int Duration, string Unit)
{
    public DateTimeOffset Until(DateTimeOffset upload) =>
        string.Equals(Unit, "years", StringComparison.Ordinal) ? upload.AddYears(Duration) : upload.AddDays(Duration);
}
