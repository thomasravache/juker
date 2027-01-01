using System.CommandLine;
using System.Globalization;
using Juker.Infrastructure.Cli;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Cli;

/// <summary>
/// <c>juker admin youtube-csv</c>: escreve a planilha do <c>import-catalog</c> a partir de uma playlist ou de um canal.
/// Só lê: quem grava no catálogo é o <c>import-catalog</c>, depois que uma pessoa conferiu a planilha (SPEC-0016).
/// </summary>
internal sealed class WriteSheetCommand(IVideoLists lists) : IAdminCommand
{
    private const int DefaultLimit = 200;
    private const int MaxLimit = 500;
    private const string WrongKind = "--kind aceita clipe, karaoke, letra, ao-vivo ou outro.";
    private const string WrongLimit = "--limit vai de 1 a 500.";
    private static readonly string WrongGenre = $"--genre aceita {SheetGenre.Accepted}.";

    private readonly Option<string> _source = new("--source") { Description = "O link da playlist, o link do canal ou o @nome dele", Required = true };
    private readonly Option<string> _kind = new("--kind") { Description = "O tipo de todas as músicas: clipe, karaoke, letra, ao-vivo ou outro", Required = true };
    private readonly Option<string> _limit = new("--limit") { Description = "Quantos itens ler, de 1 a 500 (sem ela, 200)" };
    private readonly Option<string> _genre = new("--genre") { Description = $"Os gêneros de todas as músicas, separados por vírgula: {SheetGenre.Accepted}" };
    private readonly Option<bool> _house = new("--house") { Description = "Põe todas as músicas na playlist da casa" };

    public Command Create(AdminConsole console)
    {
        var command = new Command("youtube-csv", "Monta a planilha do import-catalog a partir de uma playlist ou de um canal")
        {
            _source, _kind, _limit, _genre, _house,
        };
        command.SetAction((parse, ct) => RunAsync(parse, console, ct));
        return command;
    }

    private static int? ReadLimit(string? text)
    {
        if (text is null)
        {
            return DefaultLimit;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var limit) && limit is >= 1 and <= MaxLimit
            ? limit
            : null;
    }

    // Sem a opção, a planilha sai sem gênero. Com ela vazia, não: quem a escreveu esqueceu o valor.
    private static Genres? ReadGenres(string? text)
    {
        if (text is null)
        {
            return Genres.None;
        }

        return GenreList.Read(text) is { } genres and not Genres.None ? genres : null;
    }

    private static async Task<int> RefuseAsync(AdminConsole console, string error)
    {
        await console.Error.WriteLineAsync(error).ConfigureAwait(false);
        return 1;
    }

    private async Task<int> RunAsync(ParseResult parse, AdminConsole console, CancellationToken ct)
    {
        // Só o primeiro erro, na ordem da SPEC-0016 e da SPEC-0056: o tipo, o limite, o gênero, a chave e a playlist ou o canal.
        if (SheetKind.Read(parse.GetRequiredValue(_kind).Trim()) is not { } kind)
        {
            return await RefuseAsync(console, WrongKind).ConfigureAwait(false);
        }

        if (ReadLimit(parse.GetValue(_limit)) is not { } limit)
        {
            return await RefuseAsync(console, WrongLimit).ConfigureAwait(false);
        }

        if (ReadGenres(parse.GetValue(_genre)) is not { } genres)
        {
            return await RefuseAsync(console, WrongGenre).ConfigureAwait(false);
        }

        var listed = await lists.ReadAsync(parse.GetRequiredValue(_source), limit, ct).ConfigureAwait(false);
        if (listed.IsFailure)
        {
            return await RefuseAsync(console, listed.Error!.Message).ConfigureAwait(false);
        }

        var written = new List<ListedVideo>();
        var leftOut = new Dictionary<LeftOutReason, int>();
        foreach (var video in listed.Value)
        {
            if (LeftOutRule.Find(video) is { } reason)
            {
                leftOut[reason] = leftOut.GetValueOrDefault(reason) + 1;
            }
            else
            {
                written.Add(video!);
            }
        }

        SheetWriter.Write(console.Out, written, kind, parse.GetValue(_house), genres);
        await console.Error.WriteLineAsync(SheetSummary.Text(written.Count, leftOut)).ConfigureAwait(false);
        return 0;
    }
}
