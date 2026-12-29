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

namespace Juker.Web.Admin;

/// <summary>Entrar no painel e sair dele (SPEC-0023).</summary>
internal sealed class SignInEndpoints : IWebEndpoints
{
    private const string Address = "/admin/entrar";
    private const string Panel = "/admin";

    public void Map(IEndpointRouteBuilder routes)
    {
        routes.MapGet(Address, OpenAsync).AllowAnonymous();
        routes.MapPost(Address, SignInAsync).AllowAnonymous();
        routes.MapGroup("/admin/sair").RequireAuthorization(AccessPolicies.Staff).MapAction("", _ => Panel, SignOutAsync);
    }

    private static async Task<IResult> OpenAsync(HttpContext http, [FromServices] IConfiguration configuration)
    {
        var session = await http.AuthenticateAsync(AccessPolicies.Staff).ConfigureAwait(false);
        return session.Succeeded ? http.SeeOther(Panel) : Page(configuration, StatusCodes.Status200OK);
    }

    private static async Task<IResult> SignInAsync(
        HttpContext http,
        [FromServices] IConfiguration configuration,
        [FromServices] IStaffAccounts staff,
        [FromForm(Name = "usuario")] string? userName,
        [FromForm(Name = "senha")] string? password,
        CancellationToken cancellationToken)
    {
        var network = NetworkKey.Of(http.Connection.RemoteIpAddress);
        var entered = await staff.SignInAsync(userName ?? "", password ?? "", network, cancellationToken).ConfigureAwait(false);
        if (entered.IsFailure)
        {
            var error = entered.Error!;
            var status = error.Type is ErrorType.TooManyRequests
                ? StatusCodes.Status429TooManyRequests
                : StatusCodes.Status422UnprocessableEntity;
            return Page(configuration, status, userName, error.Message);
        }

        await http.SignInAsync(
            AccessPolicies.Staff,
            AccessSession.FromToken(entered.Value.Token),
            new AuthenticationProperties { ExpiresUtc = entered.Value.ExpiresAt }).ConfigureAwait(false);
        return http.SeeOther(Panel);
    }

    private static async Task<IResult> SignOutAsync(HttpContext http, [FromServices] IStaffAccounts staff)
    {
        // Sem o token da requisição: sair vale mesmo que a pessoa feche a página no meio.
        await staff.SignOutAsync(AccessSession.TokenOf(http.User)!, CancellationToken.None).ConfigureAwait(false);
        await http.SignOutAsync(AccessPolicies.Staff).ConfigureAwait(false);
        return http.SeeOther(Address);
    }

    private static RazorComponentResult<SignInPage> Page(
        IConfiguration configuration, int status, string? userName = null, string? error = null) =>
        new(new { UserName = userName, Error = error, Contact = configuration["Juker:Contact"] }) { StatusCode = status };
}
