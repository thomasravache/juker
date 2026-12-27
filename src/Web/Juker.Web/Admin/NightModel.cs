using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;

namespace Juker.Web.Admin;

/// <summary>Tudo o que a página "Resumo da noite" mostra (SPEC-0039).</summary>
/// <param name="ComandasEntered">Quantas comandas entraram na noite.</param>
/// <param name="Misses">O que procuraram e não acharam, na ordem da tela.</param>
public sealed record NightModel(NightSummary Summary, int ComandasEntered, IReadOnlyList<SearchMiss> Misses);
