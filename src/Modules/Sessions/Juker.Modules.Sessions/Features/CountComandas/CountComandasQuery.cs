using Juker.Infrastructure;

namespace Juker.Modules.Sessions.Features.CountComandas;

/// <summary>Quantas comandas diferentes entraram numa noite. O bar é o da requisição.</summary>
internal sealed record CountComandasQuery(DateOnly Night) : IQuery<int>;
