namespace Juker.E2ETests.Tv;

/// <summary>A tela acesa do navegador, observada: o Chromium sem janela não tem tela para apagar.</summary>
internal static class WakeLockScripts
{
    /// <summary>Anota cada pedido de tela acesa e devolve uma trava que o teste solta. Vem antes dos scripts da página.</summary>
    public const string Watch =
        """
        window.wakeLocks = [];
        Object.defineProperty(navigator, 'wakeLock', { value: { request: async type => {
          const lock = Object.assign(new EventTarget(), { type, released: false, onrelease: null, release: async () => {} });
          wakeLocks.push(lock);
          return lock;
        } } });
        """;

    /// <summary>A aba some, quando o navegador solta a trava sozinho, e volta.</summary>
    public const string HideAndShow =
        """
        () => {
          const lock = wakeLocks.at(-1);
          let isHidden = true;
          Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => isHidden ? 'hidden' : 'visible' });
          Object.defineProperty(document, 'hidden', { configurable: true, get: () => isHidden });
          lock.released = true;
          lock.dispatchEvent(new Event('release'));
          lock.onrelease?.(new Event('release'));
          document.dispatchEvent(new Event('visibilitychange', { bubbles: true }));
          isHidden = false;
          document.dispatchEvent(new Event('visibilitychange', { bubbles: true }));
        }
        """;
}
