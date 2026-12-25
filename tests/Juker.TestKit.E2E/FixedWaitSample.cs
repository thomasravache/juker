namespace Juker.TestKit.E2E;

/// <summary>
/// Amostra do SPEC-0031:UT-05, nunca executada: prova que o <c>FixedWaitScanner</c> olha todos os métodos deste
/// assembly, e não só os que um teste usa.
/// </summary>
internal static class FixedWaitSample
{
    public static Task EsperaComTaskDelay() => Task.Delay(TimeSpan.FromMilliseconds(1));
}
