using Juker.Infrastructure;
using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Features.CheckSongs;

/// <summary>Confere as músicas importadas no fornecedor dos vídeos. A falha não desfaz o que já foi conferido.</summary>
/// <param name="OnlyDue">Só as da vez da tarefa diária, em vez de todas.</param>
internal sealed record CheckSongsCommand(bool OnlyDue) : ICommand<CheckCount>;
