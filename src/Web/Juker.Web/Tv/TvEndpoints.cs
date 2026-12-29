using System.Net;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Components;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace Juker.Web.Tv;

/// <summary>A TV do bar: conectar uma vez, com o usuário e a senha do painel, e tocar a noite toda (SPEC-0021).</summary>
internal sealed class TvEndpoints : IWebEndpoints
{
    // O texto do painel manda usar os dados móveis, que o computador da TV não tem.
    private const string TooManyAttempts = "Muitas tentativas. Espere 15 minutos e tente de novo.";

    public void Map(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/tv", OpenAsync).AllowAnonymous();
        routes.MapGroup("/tv/entrar").AllowAnonymous().MapAction("", _ => "/tv", ConnectAsync);
    }

    private static async Task<IResult> OpenAsync(HttpContext http, [FromServices] IConfiguration configuration)
    {
        if (IsByNumber(http.Request))
        {
            return AddressPage(configuration, StatusCodes.Status200OK);
        }

        var tv = await http.AuthenticateAsync(AccessPolicies.Tv).ConfigureAwait(false);
        return tv.Succeeded ? new RazorComponentResult<TvScreenPage>() : new RazorComponentResult<TvConnectPage>();
    }

    private static async Task<IResult> ConnectAsync(
        HttpContext http,
        [FromServices] IConfiguration configuration,
        [FromServices] IStaffAccounts staff,
        [FromServices] IPlaybackModule playback,
        [FromForm(Name = "usuario")] string? userName,
        [FromForm(Name = "senha")] string? password,
        CancellationToken cancellationToken)
    {
        if (IsByNumber(http.Request))
        {
            return AddressPage(configuration, StatusCodes.Status422UnprocessableEntity);
        }

        // Lido antes da senha: depois dela, um pedido cancelado não deixaria saber qual painel encerrar.
        var panel = await http.AuthenticateAsync(AccessPolicies.Staff).ConfigureAwait(false);
        var network = NetworkKey.Of(http.Connection.RemoteIpAddress);
        var entered = await staff.SignInAsync(userName ?? "", password ?? "", network, cancellationToken).ConfigureAwait(false);
        if (entered.IsFailure)
        {
            return Refuse(userName, entered.Error!);
        }

        var panelToken = panel.Principal is { } person ? AccessSession.TokenOf(person) : null;
        var tv = await ConnectAndSignOutAsync(entered.Value, panelToken, staff, playback, cancellationToken).ConfigureAwait(false);
        if (!panel.None)
        {
            await http.SignOutAsync(AccessPolicies.Staff).ConfigureAwait(false);
        }

        await http.SignInAsync(
            AccessPolicies.Tv,
            AccessSession.FromToken(tv.Token),
            new AuthenticationProperties { ExpiresUtc = tv.ExpiresAt }).ConfigureAwait(false);
        http.Response.Headers.Location = "/tv";
        return TypedResults.StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>
    /// Conecta a TV e encerra a sessão que a senha abriu e a do painel que estava aberto neste navegador: o computador da TV fica
    /// no salão, ao alcance de todos. As duas acabam mesmo que conectar falhe ou que alguém feche a página no meio.
    /// </summary>
    private static async Task<TvSession> ConnectAndSignOutAsync(
        StaffSession session, string? panelToken, IStaffAccounts staff, IPlaybackModule playback, CancellationToken cancellationToken)
    {
        try
        {
            return await playback.ConnectTvAsync(session.Staff.Venue, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await staff.SignOutAsync(session.Token, CancellationToken.None).ConfigureAwait(false);
            if (panelToken is not null)
            {
                await staff.SignOutAsync(panelToken, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private static RazorComponentResult<TvConnectPage> Refuse(string? userName, Error error)
    {
        var isTooMany = error.Type is ErrorType.TooManyRequests;
        return new RazorComponentResult<TvConnectPage>(new { UserName = userName, Error = isTooMany ? TooManyAttempts : error.Message })
        {
            StatusCode = isTooMany ? StatusCodes.Status429TooManyRequests : StatusCodes.Status422UnprocessableEntity,
        };
    }

    // O YouTube recusa quase todo vídeo de página aberta por número (ADR-0024).
    private static bool IsByNumber(HttpRequest request) => IPAddress.TryParse(request.Host.Host, out _);

    private static RazorComponentResult<TvAddressPage> AddressPage(IConfiguration configuration, int status)
    {
        var publicUrl = configuration["Juker:PublicUrl"];
        var address = string.IsNullOrWhiteSpace(publicUrl) ? null : new Uri(publicUrl).Authority;
        return new RazorComponentResult<TvAddressPage>(new { Address = address }) { StatusCode = status };
    }
}
