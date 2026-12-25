using Juker.Infrastructure.Cli;
using Juker.SharedKernel;

namespace Juker.Modules.Venues.Cli;

internal static class AdminConsoleExtensions
{
    /// <summary>Mostra o motivo da recusa e devolve 1, o código de saída.</summary>
    public static async Task<int> RefuseAsync(this AdminConsole console, Error error)
    {
        await console.Error.WriteLineAsync(error.Message).ConfigureAwait(false);
        return 1;
    }
}
