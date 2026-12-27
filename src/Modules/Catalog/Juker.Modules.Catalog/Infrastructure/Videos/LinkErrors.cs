using Juker.Modules.Catalog.Domain;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>As recusas do link colado, com o texto que a pessoa lê (SPEC-0046, seção 6). As do bar e da comanda são as da busca.</summary>
internal static class LinkErrors
{
    public static readonly Error Invalid = new("LINK_INVALID", "Esse link não é de um vídeo do YouTube.", ErrorType.Validation);

    public static readonly Error LimitReached = new(
        "LINK_LIMIT_REACHED", $"Sua comanda já usou os {PastedLink.MaxPerNight} links desta noite.", ErrorType.TooManyRequests);

    /// <summary>O mesmo código da busca, com o texto próprio do link.</summary>
    public static readonly Error Unavailable = new(
        ExternalErrors.Unavailable.Code,
        "Não deu para conferir esse link agora. Procure no catálogo ou tente de novo daqui a pouco.",
        ErrorType.Unavailable);

    /// <summary>O mesmo que a fila responde.</summary>
    public static readonly Error MediaUnavailable =
        new("MEDIA_UNAVAILABLE", "Essa música não está disponível agora.", ErrorType.BusinessRule);

    /// <summary>O mesmo que a fila responde.</summary>
    public static readonly Error MediaTooLong =
        new("MEDIA_TOO_LONG", "Essa música passa do limite de duração do bar.", ErrorType.BusinessRule);
}
