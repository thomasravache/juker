using Jint;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

/// <summary>Os scripts da TV do repositório, lidos pelo Jint. Ali não existe página nem rede, e o relógio é tirado.</summary>
internal static class TvScripts
{
    private static readonly string Root = Path.Combine(FindRepository(), "src", "Web", "Juker.Web", "wwwroot", "js");

    /// <summary>Um navegador de mentira com este script importado, e tudo o que ele exporta na variável <c>script</c>.</summary>
    public static Engine Import(string file)
    {
        if (!File.Exists(Path.Combine(Root, file)))
        {
            Assert.Fail($"O arquivo wwwroot/js/{file}, da SPEC-0045, não existe.");
        }

        var engine = new Engine(options => options.EnableModules(Root));
        engine.Execute("delete globalThis.Date; delete Math.random;");
        engine.SetValue("script", engine.Modules.Import($"./{file}"));
        return engine;
    }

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
