using System.Diagnostics;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>Espera por uma condição que não está na página, onde o <c>Expect</c> do Playwright não chega.</summary>
internal static class Waiting
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    /// <summary>Confere a cada tique até valer; se o prazo passa, o teste falha dizendo o que não aconteceu.</summary>
    public static async Task UntilAsync(string what, Func<Task<bool>> done, double seconds = 10, Func<string>? describe = null)
    {
        var started = Stopwatch.GetTimestamp();
        using var timer = new PeriodicTimer(Interval);
        while (!await done())
        {
            if (Stopwatch.GetElapsedTime(started).TotalSeconds > seconds)
            {
                Assert.Fail($"Em {seconds} s não aconteceu: {what}. {describe?.Invoke()}");
            }

            await timer.WaitForNextTickAsync(TestContext.Current.CancellationToken);
        }
    }
}
