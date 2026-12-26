using System.Globalization;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Components;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Juker.Web.Guest;

/// <summary>A entrada do cliente no bar e o aviso de privacidade, que são abertos a todos (SPEC-0024).</summary>
internal sealed class EntryEndpoints : IWebEndpoints
{
    private const string Address = "/b/{slug}";
    private const string ContactKey = "Juker:Contact";

    private static readonly Error ComandaOutOfRange =
        new("COMANDA_OUT_OF_RANGE", "Comanda inválida. Confira o número na sua comanda.", ErrorType.Validation);

    public void Map(IEndpointRouteBuilder routes)
    {
        RequireContact(routes.ServiceProvider);
        routes.MapGet(Address, OpenAsync).AllowAnonymous();
        routes.MapPost(Address, EnterAsync).AllowAnonymous();
        routes.MapGet("/privacidade", ShowPrivacy).AllowAnonymous();
    }

    // O aviso promete um contato: no ar, sem ele, ninguém teria a quem pedir para apagar.
    private static void RequireContact(IServiceProvider services)
    {
        if (services.GetRequiredService<IHostEnvironment>().IsProduction()
            && string.IsNullOrWhiteSpace(services.GetRequiredService<IConfiguration>()[ContactKey]))
        {
            throw new InvalidOperationException($"Falta a configuração {ContactKey}.");
        }
    }

    private static async Task<IResult> OpenAsync(
        HttpContext http, [FromServices] IVenuesModule venues, [FromRoute] string slug, CancellationToken ct)
    {
        if (await venues.FindBySlugAsync(slug, ct).ConfigureAwait(false) is not { } venue)
        {
            return NotFound();
        }

        var session = await http.AuthenticateAsync(AccessPolicies.Guest).ConfigureAwait(false);
        return session.Succeeded
            ? http.SeeOther($"/b/{venue.Slug}/fila")
            : new RazorComponentResult<EntryPage>(new { Venue = venue, HasEnded = session.Failure is not null });
    }

    private static async Task<IResult> EnterAsync(
        HttpContext http, [AsParameters] GuestModules modules, [FromRoute] string slug, GuestForm form, CancellationToken ct)
    {
        if (await modules.Venues.FindBySlugAsync(slug, ct).ConfigureAwait(false) is not { } venue)
        {
            return NotFound();
        }

        var device = DeviceCookie.ReadOrCreate(http);
        var session = await http.AuthenticateAsync(AccessPolicies.Guest).ConfigureAwait(false);
        if (session.Succeeded
            && await modules.Blocks.IsBlockedAsync(venue.Id, http.Features.GetRequiredFeature<GuestIdentity>().Comanda, ct).ConfigureAwait(false))
        {
            return Refuse(venue, form, new Error("COMANDA_BLOCKED", GuestBands.Blocked, ErrorType.Forbidden));
        }

        // Só algarismos. A faixa do bar quem confere é o módulo.
        if (!int.TryParse(form.Comanda, NumberStyles.None, CultureInfo.InvariantCulture, out var comanda))
        {
            return Refuse(venue, form, ComandaOutOfRange);
        }

        // Daqui em diante, sem o token da requisição: entrar encerra a sessão anterior, e quem fecha a página no meio não pode
        // deixar na fila, sem dono, o que pediu com o outro número.
        var attempt = new EntryAttempt(venue.Id, comanda, form.Code ?? "", device, NetworkKey.Of(http.Connection.RemoteIpAddress));
        var entered = await modules.Sessions.EnterAsync(attempt, CancellationToken.None).ConfigureAwait(false);
        if (entered.IsFailure)
        {
            return Refuse(venue, form, entered.Error!);
        }

        await RemoveFromOtherComandasAsync(modules.Queue, entered.Value.Guest).ConfigureAwait(false);
        await http.SignInAsync(
            AccessPolicies.Guest,
            AccessSession.FromToken(entered.Value.Token),
            new AuthenticationProperties { ExpiresUtc = entered.Value.ExpiresAt }).ConfigureAwait(false);
        return http.SeeOther($"/b/{venue.Slug}/buscar");
    }

    /// <summary>Tira da fila o que este aparelho pediu com outro número. A que toca continua.</summary>
    private static async Task RemoveFromOtherComandasAsync(IQueueModule queue, GuestIdentity guest)
    {
        var snapshot = await queue.GetAsync(guest.Venue, CancellationToken.None).ConfigureAwait(false);
        foreach (var item in snapshot.Next.Where(item => item.DeviceId == guest.DeviceId && item.Comanda != guest.Comanda))
        {
            // A recusa quer dizer que o pedido começou a tocar ou saiu da fila agora: não há o que tirar.
            var before = guest with { Comanda = item.Comanda!.Value };
            await queue.RemoveOwnAsync(before, item.RequestId, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static RazorComponentResult<PrivacyPage> ShowPrivacy([FromServices] IConfiguration configuration) =>
        new(new { Contact = configuration[ContactKey] });

    private static RazorComponentResult<EntryPage> Refuse(VenueInfo venue, GuestForm form, Error refusal) =>
        new(new { Venue = venue, form.Comanda, form.Code, Refusal = refusal })
        {
            StatusCode = refusal.Type is ErrorType.TooManyRequests
                ? StatusCodes.Status429TooManyRequests
                : StatusCodes.Status422UnprocessableEntity,
        };

    private static RazorComponentResult<VenueNotFoundPage> NotFound() => new() { StatusCode = StatusCodes.Status404NotFound };
}
