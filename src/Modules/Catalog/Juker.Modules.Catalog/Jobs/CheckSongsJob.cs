using Juker.Infrastructure;
using Juker.Infrastructure.Jobs;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Features.CheckSongs;

namespace Juker.Modules.Catalog.Jobs;

/// <summary>Confere as músicas da vez no fornecedor dos vídeos (SPEC-0038).</summary>
internal sealed class CheckSongsJob(ICommandHandler<CheckSongsCommand, CheckCount> check) : IDailyJob
{
    public string Name => "conferência das músicas do catálogo";

    // Fornecedor fora do ar ou servidor sem chave não é defeito da tarefa: o motivo já foi para o log, e amanhã ela tenta de novo.
    public Task RunAsync(CancellationToken cancellationToken) => check.Handle(new CheckSongsCommand(OnlyDue: true), cancellationToken);
}
