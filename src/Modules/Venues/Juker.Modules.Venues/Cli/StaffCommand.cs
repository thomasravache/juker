using System.CommandLine;
using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Features.FindVenue;
using Juker.Modules.Venues.Features.SaveStaff;
using Juker.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Juker.Modules.Venues.Cli;

/// <summary><c>juker admin staff</c>: cria uma pessoa da equipe ou gera senha nova para ela.</summary>
internal sealed class StaffCommand(
    IQueryHandler<FindVenueBySlugQuery, VenueInfo?> findVenue,
    ICommandHandler<SaveStaffCommand, SavedStaff> saveStaff,
    TenantScope tenant,
    IConfiguration configuration) : IAdminCommand
{
    private static readonly Error VenueNotFound = new("VENUE_NOT_FOUND", "Não achei esse bar.", ErrorType.NotFound);

    private readonly Option<string> _venue = new("--venue") { Description = "O slug do bar", Required = true };
    private readonly Option<string> _user = new("--user") { Description = "O usuário, para entrar no painel", Required = true };
    private readonly Option<string> _name = new("--name") { Description = "O nome da pessoa" };

    public Command Create(AdminConsole console)
    {
        var command = new Command("staff", "Cria uma pessoa da equipe ou gera senha nova para ela") { _venue, _user, _name };
        command.SetAction((parse, ct) => RunAsync(parse, console, ct));
        return command;
    }

    private async Task<int> RunAsync(ParseResult parse, AdminConsole console, CancellationToken ct)
    {
        // Só o primeiro erro, na ordem da tabela da SPEC-0011: o bar antes do usuário e do nome.
        var found = await findVenue.Handle(new FindVenueBySlugQuery(parse.GetRequiredValue(_venue)), ct).ConfigureAwait(false);
        if (found.Value is not { } venue)
        {
            return await console.RefuseAsync(VenueNotFound).ConfigureAwait(false);
        }

        var userName = OptionLimits.UserName(parse.GetRequiredValue(_user));
        var name = parse.GetValue(_name) is { } text ? OptionLimits.Name(text) : null;
        if ((userName.Error ?? name?.Error) is { } error)
        {
            return await console.RefuseAsync(error).ConfigureAwait(false);
        }

        tenant.Use(venue.Id);
        var saved = await saveStaff.Handle(new SaveStaffCommand(venue.Id, userName.Value, name?.Value), ct).ConfigureAwait(false);
        if (saved.IsFailure)
        {
            return await console.RefuseAsync(saved.Error!).ConfigureAwait(false);
        }

        var (outcome, person, password) = saved.Value;
        await console.Out.WriteLineAsync(CommandOutput.Staff(outcome, venue, person, password, configuration["Juker:PublicUrl"]))
            .ConfigureAwait(false);
        return 0;
    }
}
