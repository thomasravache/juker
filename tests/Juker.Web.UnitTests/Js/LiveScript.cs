using Jint;
using Jint.Native;
using Xunit;

namespace Juker.Web.UnitTests.Js;

/// <summary>As funções que decidem do <c>live.js</c> do repositório, importadas pelo Jint, onde não existe página nem rede.</summary>
internal sealed class LiveScript
{
    private static readonly string Folder = Path.Combine(FindRepository(), "src", "Web", "Juker.Web", "wwwroot", "js");

    private readonly Engine _engine;
    private readonly JsValue _shouldSwap;
    private readonly JsValue _nextStep;

    private LiveScript(Engine engine)
    {
        _engine = engine;
        var script = engine.Modules.Import("./live.js");
        _shouldSwap = script.Get("shouldSwap");
        _nextStep = script.Get("nextStep");
    }

    public static string FullPath { get; } = Path.Combine(Folder, "live.js");

    public static LiveScript Load()
    {
        RequireFile();
        return new LiveScript(new Engine(options => options.EnableModules(Folder)));
    }

    /// <summary>Sem o arquivo, o teste diz o que falta, em vez de quebrar na leitura.</summary>
    public static void RequireFile() => Assert.True(File.Exists(FullPath), "O arquivo wwwroot/js/live.js, da SPEC-0048, não existe.");

    /// <summary><c>shouldSwap(last, text, busy)</c>: diz se a resposta entra.</summary>
    public bool ShouldSwap(string? last, string text, bool busy) => _engine.Invoke(_shouldSwap, last, text, busy).AsBoolean();

    /// <summary>
    /// <c>nextStep(failures, status)</c>: o que fazer com o que voltou da pergunta, dadas as falhas seguidas até ali. Devolve
    /// <c>{ step, failures }</c>, com as falhas seguidas contando esta.
    /// </summary>
    /// <param name="failures">Falhas seguidas antes desta resposta.</param>
    /// <param name="status">
    /// O <c>status</c> do <c>fetch</c>, que com <c>redirect: 'manual'</c> é 0 num redirecionamento; nulo quando não houve
    /// resposta (rede fora ou demora).
    /// </param>
    /// <returns>
    /// <c>text</c>: o texto pode entrar e o aviso some; <c>open</c>: abrir a página; <c>wait</c>: nada; <c>warn</c>: mostrar o aviso.
    /// </returns>
    public (string Step, int Failures) NextStep(int failures, int? status)
    {
        var next = _engine.Invoke(_nextStep, failures, status).AsObject();
        return (next.Get("step").AsString(), (int)next.Get("failures").AsNumber());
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
