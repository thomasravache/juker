using System.Net;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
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
        routes.MapPost("/tv/entrar", ConnectAsync).AllowAnonymous();
    }

    private static async Task<IResult> OpenAsync(HttpContext http, IConfiguration configuration)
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
        IConfiguration configuration,
        IStaffAccounts staff,
        IPlaybackModule playback,
        [FromForm(Name = "usuario")] string? userName,
        [FromForm(Name = "senha")] string? password,
        CancellationToken cancellationToken)
    {
        if (IsByNumber(http.Request))
        {
            return AddressPage(configuration, StatusCodes.Status422UnprocessableEntity);
        }

        var network = NetworkKey.Of(http.Connection.RemoteIpAddress);
        var entered = await staff.SignInAsync(userName ?? "", password ?? "", network, cancellationToken).ConfigureAwait(false);
        if (entered.IsFailure)
        {
            return Refuse(userName, entered.Error!);
        }

        var tv = await ConnectAndSignOutAsync(entered.Value, staff, playback, cancellationToken).ConfigureAwait(false);
        await ClosePanelAsync(http, staff).ConfigureAwait(false);
        await http.SignInAsync(
            AccessPolicies.Tv,
            AccessSession.FromToken(tv.Token),
            new AuthenticationProperties { ExpiresUtc = tv.ExpiresAt }).ConfigureAwait(false);
        http.Response.Headers.Location = "/tv";
        return TypedResults.StatusCode(StatusCodes.Status303SeeOther);
    }

    private static async Task<TvSession> ConnectAndSignOutAsync(
        StaffSession session, IStaffAccounts staff, IPlaybackModule playback, CancellationToken cancellationToken)
    {
        try
        {
            return await playback.ConnectTvAsync(session.Staff.Venue, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // Sem o cancelamento: quem fecha a página no meio não pode deixar a sessão da equipe aberta.
            await staff.SignOutAsync(session.Token, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>Encerra o painel que estava aberto neste navegador: o computador da TV fica no salão, ao alcance de todos.</summary>
    private static async Task ClosePanelAsync(HttpContext http, IStaffAccounts staff)
    {
        var panel = await http.AuthenticateAsync(AccessPolicies.Staff).ConfigureAwait(false);
        if (panel.None)
        {
            return;
        }

        if (panel.Principal is { } person && AccessSession.TokenOf(person) is { } token)
        {
            await staff.SignOutAsync(token, CancellationToken.None).ConfigureAwait(false);
        }

        await http.SignOutAsync(AccessPolicies.Staff).ConfigureAwait(false);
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
