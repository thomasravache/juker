using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Contracts;

/// <summary>Músicas que não estão no catálogo do bar.</summary>
public interface IExternalCatalog
{
    /// <summary>Se há chave da API. Sem ela, nada de fora aparece em tela nenhuma.</summary>
    bool IsConfigured { get; }

    /// <summary>Se este bar está ligado: há chave, o bar aceita e as regras dele deixam (<see cref="VenueRules.HasExternalSongs"/>).</summary>
    Task<bool> IsEnabledAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>O bar aceita ou não. Nasce aceitando e não muda na virada da noite.</summary>
    Task SetEnabledAsync(VenueId venue, bool enabled, CancellationToken cancellationToken);

    /// <summary>Quantas buscas a comanda ainda tem nesta noite; nunca menos que 0.</summary>
    Task<int> CountSearchesLeftAsync(GuestIdentity guest, CancellationToken cancellationToken);

    /// <summary>Busca em nome da comanda. Texto já buscado há até 7 dias, no mesmo modo, não gasta nada.</summary>
    /// <param name="karaoke">Se é para achar a versão karaokê do que a comanda digitou.</param>
    Task<Result<ExternalResults>> SearchAsync(GuestIdentity guest, string text, bool karaoke, CancellationToken cancellationToken);

    /// <summary>
    /// Uma busca já feita, sem gastar. Nulo se não é desta comanda, neste bar e nesta noite, ou se o bar está desligado.
    /// </summary>
    Task<ExternalResults?> FindSearchAsync(GuestIdentity guest, Guid searchId, CancellationToken cancellationToken);

    /// <summary>
    /// A comanda pediu esta música de uma busca de karaokê: o tipo dela passa a ser Karaokê. Só vale para a que veio de fora, do
    /// tipo Outro, trazida por uma busca de karaokê desta comanda, neste bar e nesta noite; nos outros casos, nada muda.
    /// </summary>
    Task MarkKaraokeAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken);

    /// <summary>
    /// A música do link que a comanda colou, pronta para ser pedida. O endereço é só lido, nunca aberto. Cada comanda tem 10 links
    /// por noite, e o de um vídeo que o Juker já conhece não gasta nenhum.
    /// </summary>
    /// <param name="link">O link como foi colado.</param>
    Task<Result<MediaItem>> AddByLinkAsync(GuestIdentity guest, string link, CancellationToken cancellationToken);
}
