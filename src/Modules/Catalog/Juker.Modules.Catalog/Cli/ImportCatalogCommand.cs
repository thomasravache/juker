using System.CommandLine;
using System.Text;
using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Modules.Catalog.Features.ImportSongs;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Cli;

/// <summary><c>juker admin import-catalog</c>: põe e atualiza músicas a partir de uma planilha CSV.</summary>
internal sealed class ImportCatalogCommand(
    IVenuesModule venues,
    ICommandHandler<ImportSongsCommand, ImportedSongs> importSongs,
    TenantScope tenant) : IAdminCommand
{
    private const string StandardInput = "-";
    private const string VenueNotFound = "Não achei esse bar.";

    private readonly Option<string> _file = new("--file") { Description = "A planilha em CSV UTF-8, ou - para ler da entrada", Required = true };
    private readonly Option<string> _venue = new("--venue") { Description = "O slug do bar dono das músicas da casa" };

    public Command Create(AdminConsole console)
    {
        var command = new Command("import-catalog", "Põe e atualiza músicas no catálogo a partir de uma planilha") { _file, _venue };
        command.SetAction((parse, ct) => RunAsync(parse, console, ct));
        return command;
    }

    private static Result<SongSheet> Read(string path, bool hasVenue, AdminConsole console)
    {
        if (string.Equals(path, StandardInput, StringComparison.Ordinal))
        {
            return SongSheet.Read(console.In, hasVenue);
        }

        try
        {
            // Sem adivinhar a codificação: um arquivo em UTF-16 também não é UTF-8.
            using var file = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: false);
            return SongSheet.Read(file, hasVenue);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Result<SongSheet>.Failure(
                new Error("SHEET_UNREADABLE", $"Não consegui ler o arquivo {path}.", ErrorType.Validation));
        }
    }

    private static async Task<int> RefuseAsync(AdminConsole console, params IReadOnlyList<string> lines)
    {
        foreach (var line in lines)
        {
            await console.Error.WriteLineAsync(line).ConfigureAwait(false);
        }

        return 1;
    }

    private async Task<int> RunAsync(ParseResult parse, AdminConsole console, CancellationToken ct)
    {
        // Só o primeiro erro, na ordem da SPEC-0015: o arquivo, o bar e as linhas.
        var slug = parse.GetValue(_venue);
        var sheet = Read(parse.GetRequiredValue(_file), slug is not null, console);
        if (sheet.IsFailure)
        {
            return await RefuseAsync(console, sheet.Error!.Message).ConfigureAwait(false);
        }

        var venue = slug is null ? null : await venues.FindBySlugAsync(slug, ct).ConfigureAwait(false);
        if (slug is not null && venue is null)
        {
            return await RefuseAsync(console, VenueNotFound).ConfigureAwait(false);
        }

        if (sheet.Value.LineErrors.Count > 0)
        {
            return await RefuseAsync(console, sheet.Value.LineErrors).ConfigureAwait(false);
        }

        if (venue is not null)
        {
            tenant.Use(venue.Id);
        }

        var songs = new ImportSongsCommand(sheet.Value.Songs, venue?.Id, sheet.Value.HasGenres);
        var imported = await importSongs.Handle(songs, ct).ConfigureAwait(false);
        await console.Out.WriteLineAsync(ImportOutput.Text(imported.Value)).ConfigureAwait(false);
        return 0;
    }
}
