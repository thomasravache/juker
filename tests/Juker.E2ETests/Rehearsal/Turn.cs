using Juker.E2ETests.Tv;

namespace Juker.E2ETests.Rehearsal;

/// <summary>Uma vez de tocar, como as telas a mostraram.</summary>
/// <param name="Song">A música que a TV começou.</param>
/// <param name="Comanda">De quem é o pedido.</param>
/// <param name="Waiting">As comandas que esperavam logo depois do começo, na ordem da fila.</param>
internal sealed record Turn(BarSong Song, string Comanda, IReadOnlyList<string> Waiting);
