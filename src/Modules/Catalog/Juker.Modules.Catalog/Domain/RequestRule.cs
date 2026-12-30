#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0055): lança NotImplementedException até a implementação

using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Domain;

/// <summary>
/// O que o cliente de um bar pode pedir (SPEC-0055, seção 4). A busca, as sugestões, o pedido e o link usam esta mesma função: o
/// que a tela esconde é o que o servidor recusa.
/// </summary>
public static class RequestRule
{
    /// <summary>
    /// Se as regras do bar deixam o cliente pedir a música. Se ela toca e se cabe na duração máxima são outras perguntas, de quem
    /// chama.
    /// </summary>
    public static bool Allows(MediaItem song, VenueRules rules) => throw new NotImplementedException();
}
