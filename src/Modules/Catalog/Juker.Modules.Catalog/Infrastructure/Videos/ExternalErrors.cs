using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>As recusas da busca fora do catálogo, com o texto que a pessoa lê (SPEC-0014, seção 6).</summary>
internal static class ExternalErrors
{
    public static readonly Error Off = new("EXTERNAL_OFF", "O bar não está aceitando músicas do YouTube.", ErrorType.Forbidden);

    public static readonly Error ComandaBlocked = new(
        "COMANDA_BLOCKED",
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
        ErrorType.Forbidden);

    public static readonly Error Unavailable = new(
        "EXTERNAL_UNAVAILABLE", "A busca no YouTube está indisponível agora. Procure no catálogo do bar.", ErrorType.Unavailable);

    public static Error LimitReached(int limit) => new(
        "EXTERNAL_LIMIT_REACHED",
        $"Sua comanda já usou {(limit == 1 ? "a busca" : $"as {limit} buscas")} desta noite. Procure no catálogo do bar.",
        ErrorType.TooManyRequests);
}
