using System.CommandLine;
using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Features.ListStaff;
using Juker.Modules.Venues.Features.SaveVenue;
using Juker.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Juker.Modules.Venues.Cli;

/// <summary><c>juker admin venue</c>: cria o bar, muda as regras da noite e mostra como ficou.</summary>
internal sealed class VenueCommand(
    ICommandHandler<SaveVenueCommand, SavedVenue> saveVenue,
    IQueryHandler<ListStaffQuery, IReadOnlyList<StaffLine>> listStaff,
    TenantScope tenant,
    IConfiguration configuration) : IAdminCommand
{
    // Tudo como texto: valor errado recebe o erro da própria opção, e não o do leitor de comandos.
    private readonly Option<string> _slug = new("--slug") { Description = "O endereço do bar: /b/<slug>", Required = true };
    private readonly Option<string> _name = new("--name") { Description = "O nome do bar" };
    private readonly Option<string> _comandas = new("--comandas") { Description = "Os números de comanda que valem, como 1-300" };
    private readonly Option<string> _maxPending = new("--max-pending") { Description = "Músicas esperando por comanda, de 1 a 10" };
    private readonly Option<string> _maxMinutes = new("--max-minutes") { Description = "Duração máxima do vídeo, de 3 a 20 minutos" };
    private readonly Option<string> _repeatMinutes = new("--repeat-minutes") { Description = "Espera para repetir uma música, de 0 a 240 minutos" };
    private readonly Option<string> _nightCutoff = new("--night-cutoff") { Description = "Hora em que a noite vira, de 00:00 a 11:59" };
    private readonly Option<string> _externalSearches = new("--external-searches") { Description = "Buscas no YouTube por comanda em cada noite, de 0 a 50" };
    private readonly Option<string> _votesToRemove = new("--votes-to-remove") { Description = "Votos contra que tiram a música da fila, de 0 a 50; 0 desliga" };
    private readonly Option<string> _karaoke = new("--karaoke") { Description = "Se o bar tem karaokê: sim ou nao" };
    private readonly Option<string> _genres = new("--genres") { Description = "Os gêneros que o cliente pode pedir, separados por vírgula, ou todos" };
    private readonly Option<string> _externalAnyGenre = new("--external-any-genre") { Description = "Com gêneros escolhidos, se o bar aceita também músicas do YouTube, de qualquer gênero: sim ou nao" };

    public Command Create(AdminConsole console)
    {
        var command = new Command("venue", "Cria o bar ou muda as regras da noite, e mostra como ficou")
        {
            _slug, _name, _comandas, _maxPending, _maxMinutes, _repeatMinutes, _nightCutoff, _externalSearches, _votesToRemove, _karaoke,
            _genres, _externalAnyGenre,
        };
        command.SetAction((parse, ct) => RunAsync(parse, console, ct));
        return command;
    }

    private async Task<int> RunAsync(ParseResult parse, AdminConsole console, CancellationToken ct)
    {
        var slug = OptionLimits.Slug(parse.GetRequiredValue(_slug));
        var name = Check(parse, _name, OptionLimits.Name);
        var comandas = Check(parse, _comandas, OptionLimits.Comandas);
        var maxPending = Check(parse, _maxPending, OptionLimits.MaxPending);
        var maxMinutes = Check(parse, _maxMinutes, OptionLimits.MaxMinutes);
        var repeatMinutes = Check(parse, _repeatMinutes, OptionLimits.RepeatMinutes);
        var nightCutoff = Check(parse, _nightCutoff, OptionLimits.NightCutoff);
        var externalSearches = Check(parse, _externalSearches, OptionLimits.ExternalSearches);
        var votesToRemove = Check(parse, _votesToRemove, OptionLimits.VotesToRemove);
        var karaoke = Check(parse, _karaoke, OptionLimits.Karaoke);
        var genres = Check(parse, _genres, OptionLimits.Genres);
        var externalAnyGenre = Check(parse, _externalAnyGenre, OptionLimits.ExternalAnyGenre);

        // Só o primeiro erro, na ordem da tabela da SPEC-0011; depois a opção da SPEC-0014, a da SPEC-0019, a da SPEC-0055 e as
        // duas da SPEC-0057.
        var error = slug.Error ?? name?.Error ?? comandas?.Error ?? maxPending?.Error ?? maxMinutes?.Error
            ?? repeatMinutes?.Error ?? nightCutoff?.Error ?? externalSearches?.Error ?? votesToRemove?.Error ?? karaoke?.Error
            ?? genres?.Error ?? externalAnyGenre?.Error;
        if (error is not null)
        {
            return await console.RefuseAsync(error).ConfigureAwait(false);
        }

        var changes = new VenueChanges
        {
            Name = name?.Value,
            Comandas = comandas?.Value,
            MaxPending = maxPending?.Value,
            MaxVideoDuration = maxMinutes?.Value,
            RepeatWindow = repeatMinutes?.Value,
            NightCutoff = nightCutoff?.Value,
            ExternalSearches = externalSearches?.Value,
            VotesToRemove = votesToRemove?.Value,
            Karaoke = karaoke?.Value,
            Genres = genres?.Value,
            ExternalSongsOfAnyGenre = externalAnyGenre?.Value,
        };
        var saved = await saveVenue.Handle(new SaveVenueCommand(slug.Value, changes), ct).ConfigureAwait(false);
        if (saved.IsFailure)
        {
            return await console.RefuseAsync(saved.Error!).ConfigureAwait(false);
        }

        var (outcome, venue, rules) = saved.Value;
        tenant.Use(venue.Id);
        var staff = await listStaff.Handle(new ListStaffQuery(), ct).ConfigureAwait(false);
        await console.Out.WriteLineAsync(CommandOutput.Venue(outcome, venue, rules, staff.Value, configuration["Juker:PublicUrl"]))
            .ConfigureAwait(false);
        return 0;
    }

    // Nulo: a opção não foi informada.
    private static Result<T>? Check<T>(ParseResult parse, Option<string> option, Func<string, Result<T>> limit) =>
        parse.GetValue(option) is { } text ? limit(text) : null;
}
