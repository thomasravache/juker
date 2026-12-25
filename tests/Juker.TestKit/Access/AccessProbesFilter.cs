using Juker.Modules.Playback.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;

namespace Juker.TestKit.Access;

/// <summary>Mapeia as rotas de prova depois de o <c>Program.cs</c> montar tudo, para passarem por todos os middlewares dele.</summary>
internal sealed class AccessProbesFilter : IStartupFilter
{
    private const string Probe = "/_prova";
    private const string GuestArea = "/b/{slug}";
    private const string StaffArea = "/admin";
    private const string TvArea = "/api/v1/tv";

    private static readonly string[] GetAndPost = [HttpMethods.Get, HttpMethods.Post];
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(1);

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(Map);
    };

    private static void Map(IEndpointRouteBuilder routes)
    {
        // As três áreas com política: quem entrou recebe o bar da própria identidade.
        routes.MapMethods($"{GuestArea}{Probe}", GetAndPost, GuestVenue).RequireAuthorization(AccessPolicies.Guest);
        routes.MapMethods($"{StaffArea}{Probe}", GetAndPost, StaffVenue).RequireAuthorization(AccessPolicies.Staff);
        routes.MapMethods($"{TvArea}{Probe}", GetAndPost, TvVenue).RequireAuthorization(AccessPolicies.Tv);

        // PUT, para não disputar o GET da tela do painel.
        routes.MapPut(StaffArea, StaffVenue).RequireAuthorization(AccessPolicies.Staff);

        // Sem o cast, o método viraria um RequestDelegate, que joga a resposta fora.
        routes.MapGet($"{GuestArea}{Probe}/entrou", (Delegate)ReadGuestAsync).AllowAnonymous();
        routes.Map($"{Probe}/conexao", ReadConnection).AllowAnonymous();
        routes.MapPost($"{Probe}/entrar", SignInAsync).AllowAnonymous();
        routes.MapPost($"{Probe}/sair", SignOutAsync).AllowAnonymous();

        // De propósito sem política nem AllowAnonymous.
        routes.MapGet($"{Probe}/sem-declaracao", () => TypedResults.Ok());
    }

    private static VenueAnswer GuestVenue(HttpContext http) => new(http.Features.GetRequiredFeature<GuestIdentity>().Venue.Value);

    private static VenueAnswer StaffVenue(HttpContext http) => new(http.Features.GetRequiredFeature<StaffIdentity>().Venue.Value);

    private static VenueAnswer TvVenue(HttpContext http) => new(http.Features.GetRequiredFeature<TvIdentity>().Venue.Value);

    private static async Task<EntryAnswer> ReadGuestAsync(HttpContext http)
    {
        var entry = await http.AuthenticateAsync(AccessPolicies.Guest);
        return entry.Succeeded
            ? new EntryAnswer(http.Features.GetRequiredFeature<GuestIdentity>().Venue.Value, "succeeded")
            : new EntryAnswer(null, entry.None ? "none" : "failure");
    }

    // O objeto volta sem TypedResults.Ok, que poria 200 por cima do status de uma recusa reexecutada aqui.
    private static ConnectionAnswer ReadConnection(HttpContext http) =>
        new(NetworkKey.Of(http.Connection.RemoteIpAddress), http.Request.Scheme, http.Request.Host.Value);

    private static async Task<IResult> SignInAsync(SessionRequest request, HttpContext http, TimeProvider time)
    {
        await http.SignInAsync(
            request.Policy,
            AccessSession.FromToken(request.Token),
            new AuthenticationProperties { ExpiresUtc = time.GetUtcNow() + SessionLifetime });
        return TypedResults.NoContent();
    }

    private static async Task<IResult> SignOutAsync(SessionRequest request, HttpContext http)
    {
        await http.SignOutAsync(request.Policy);
        return TypedResults.NoContent();
    }

    private sealed record VenueAnswer(Guid Venue);

    private sealed record EntryAnswer(Guid? Venue, string Result);

    private sealed record ConnectionAnswer(string Network, string Scheme, string? Host);

    private sealed record SessionRequest(string Policy, string Token);
}
