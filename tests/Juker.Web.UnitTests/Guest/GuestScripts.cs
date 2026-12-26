namespace Juker.Web.UnitTests.Guest;

/// <summary>Onde ficam os scripts do cliente no repositório.</summary>
internal static class GuestScripts
{
    public static string Folder { get; } = Path.Combine(FindRepository(), "src", "Web", "Juker.Web", "wwwroot", "js", "guest");

    private static string FindRepository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Juker.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"Juker.slnx não encontrado acima de '{AppContext.BaseDirectory}'.");
    }
}
