#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0013): lança NotImplementedException até a implementação
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Sessions.Domain;

/// <summary>O código e o passe da TV: uma conta com o segredo do bar e o relógio (SPEC-0013, seção 6).</summary>
public static class TvPin
{
    /// <summary>O par que a TV mostra neste instante.</summary>
    public static VenuePin At(byte[] secret, DateTimeOffset now) => throw new NotImplementedException();

    /// <summary>Se o texto é o passe da janela deste instante ou o da anterior.</summary>
    public static bool AcceptsPass(byte[] secret, DateTimeOffset now, string text) => throw new NotImplementedException();

    /// <summary>Se o texto é o código de 4 dígitos da janela deste instante ou o da anterior.</summary>
    public static bool AcceptsCode(byte[] secret, DateTimeOffset now, string text) => throw new NotImplementedException();
}
