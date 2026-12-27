using System.Collections;
using System.Text.RegularExpressions;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>
/// Os campos de uma linha cuja limpeza estoura o limite de tempo. A exceção é a que uma expressão lançaria, na hora em que o
/// redator volta aos campos para limpá-los: assim o teste não precisa de um texto lento, que dependeria da máquina.
/// </summary>
internal sealed class TimedOutFields(params KeyValuePair<string, string>[] fields) : IReadOnlyList<KeyValuePair<string, string>>
{
    // Na primeira leitura o redator só procura quais campos são secretos.
    private const int Cleaning = 2;

    private int _reads;

    /// <summary>Se a exceção já saiu.</summary>
    public bool HasTimedOut => _reads >= Cleaning;

    public int Count => fields.Length;

    public KeyValuePair<string, string> this[int index] => fields[index];

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => ++_reads == Cleaning
        ? throw new RegexMatchTimeoutException()
        : fields.AsEnumerable().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
