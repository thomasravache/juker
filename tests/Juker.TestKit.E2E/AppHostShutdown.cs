namespace Juker.TestKit.E2E;

/// <summary>
/// Fixture de assembly que desliga o AppHost compartilhado no fim da execução (SPEC-0031). Não o liga: quem liga é o
/// primeiro <see cref="AspireAppFixture"/>, então uma execução só com testes <c>Unit</c> não sobe nada.
/// </summary>
public sealed class AppHostShutdown : IAsyncDisposable
{
    public ValueTask DisposeAsync() => SharedAppHost.Run.DisposeAsync();
}
