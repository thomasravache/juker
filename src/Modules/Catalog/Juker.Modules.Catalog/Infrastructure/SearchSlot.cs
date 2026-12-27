using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Infrastructure;

/// <summary>A resposta de <see cref="SearchLedger.ReserveAsync"/>.</summary>
/// <param name="Verdict">Se a busca pode seguir.</param>
/// <param name="Search">A busca da comanda, já gravada; nula se foi recusada.</param>
/// <param name="Sent">A vaga da chamada que tem de sair; nula se o resultado já estava guardado ou se foi recusada.</param>
internal sealed record SearchSlot(SearchVerdict Verdict, ExternalSearch? Search = null, SentSearch? Sent = null);
