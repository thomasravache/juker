using Juker.Infrastructure;

namespace Juker.Modules.Catalog.Features.MarkUnplayable;

/// <summary>Tira a música do ar em todos os bares, até uma conferência ou uma importação a trazer de volta. Devolve se ela tocava.</summary>
internal sealed record MarkUnplayableCommand(Guid MediaId) : ICommand<bool>;
