using Jint;
using Jint.Native;
using Juker.Web.UnitTests.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Js;

/// <summary>
/// As funções que decidem do <c>guest/search.js</c> do repositório, importadas pelo Jint, onde não existe página nem rede. Os
/// nomes e o que cada uma recebe e devolve estão nos métodos daqui (SPEC-0054, seção 6).
/// </summary>
internal sealed class SearchScript
{
    private readonly Engine _engine;
    private readonly JsValue _textToAsk;
    private readonly JsValue _nextStep;

    private SearchScript(Engine engine)
    {
        _engine = engine;
        var script = engine.Modules.Import("./guest/search.js");
        _textToAsk = script.Get("textToAsk");
        _nextStep = script.Get("nextStep");
    }

    private static string FullPath { get; } = Path.Combine(GuestScripts.Folder, "search.js");

    public static SearchScript Load()
    {
        // Sem o arquivo, o teste diz o que falta, em vez de quebrar na leitura.
        Assert.True(File.Exists(FullPath), "O arquivo wwwroot/js/guest/search.js, da SPEC-0054, não existe.");
        return new SearchScript(new Engine(options => options.EnableModules(Path.GetDirectoryName(GuestScripts.Folder)!)));
    }

    /// <summary><c>textToAsk(shown, typed)</c>: o que perguntar ao servidor quando a pessoa para de digitar.</summary>
    /// <param name="shown">O texto da lista que está na tela, como foi perguntado; vazio quando são as sugestões.</param>
    /// <param name="typed">O que está no campo, com os espaços das pontas.</param>
    /// <returns>O texto sem os espaços das pontas; vazio para as sugestões, com menos de 2 caracteres; nulo para não perguntar.</returns>
    public string? TextToAsk(string shown, string typed)
    {
        var text = _engine.Invoke(_textToAsk, shown, typed);
        return text.IsNull() ? null : text.AsString();
    }

    /// <summary><c>nextStep(asked, typed, status, busy)</c>: o que fazer com o que voltou da pergunta.</summary>
    /// <param name="asked">O texto perguntado, como o <c>textToAsk</c> o devolveu.</param>
    /// <param name="typed">O que está no campo agora, com os espaços das pontas.</param>
    /// <param name="status">
    /// O <c>status</c> do <c>fetch</c>, que com <c>redirect: 'manual'</c> é 0 num redirecionamento; nulo quando não houve
    /// resposta: rede fora, demora ou pergunta cancelada pela seguinte.
    /// </param>
    /// <param name="busy">Se um botão da lista está sendo tocado.</param>
    /// <returns>
    /// <c>swap</c>: a lista entra e o aviso some; <c>drop</c>: nada muda; <c>hold</c>: decidir de novo quando o botão for solto;
    /// <c>open</c>: abrir a página; <c>warn</c>: mostrar o aviso e manter a lista.
    /// </returns>
    public string NextStep(string asked, string typed, int? status, bool busy = false) =>
        _engine.Invoke(_nextStep, asked, typed, status, busy).AsString();
}
