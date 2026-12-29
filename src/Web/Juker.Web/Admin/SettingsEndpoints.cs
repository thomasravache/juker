using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Components;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Juker.Web.Admin;

/// <summary>A página "Ajustes" e as ações dela (SPEC-0040). O bar e a pessoa são sempre os da sessão, nunca os do formulário.</summary>
internal sealed class SettingsEndpoints : IPanelEndpoints
{
    public const string Address = "/admin/ajustes";

    // Aqui, e não no módulo da TV, que não sabe quem mandou.
    private static readonly Action<ILogger, Guid, Guid, Exception?> LogDisconnectTv = LoggerMessage.Define<Guid, Guid>(
        LogLevel.Information, new EventId(1, nameof(LogDisconnectTv)), "TV do bar {VenueId} desconectada por {StaffId}");

    public void Map(IEndpointRouteBuilder panel)
    {
        var settings = panel.MapGroup(Address);
        settings.MapGet("", OpenAsync);
        settings.MapPost("", SaveAsync);
        settings.MapAction("/voltar-a-tocar", Screen, BringBackAsync);
        settings.MapAction("/senha", Screen, ChangePasswordAsync);
        settings.MapAction("/tv/desconectar", Screen, DisconnectTvAsync);

        static string Screen(HttpContext http) => Address;
    }

    private static async Task<IResult> OpenAsync(
        HttpContext http, [AsParameters] SettingsModules modules, [FromQuery(Name = "feito")] string? done, CancellationToken ct)
    {
        var model = await modules.ReadAsync(StaffOf(http).Venue, ct).ConfigureAwait(false);
        return Page(StatusCodes.Status200OK, model with { Done = done });
    }

    private static async Task<IResult> SaveAsync(
        HttpContext http, [AsParameters] SettingsModules modules, SettingsForm form, CancellationToken ct)
    {
        var staff = StaffOf(http);
        var settings = form.ToSettings();
        var model = await modules.ReadAsync(staff.Venue, ct).ConfigureAwait(false);
        if (!string.Equals(form.Seen, model.Form.Seen, StringComparison.Ordinal) && !IsInForce(settings, model))
        {
            return Page(StatusCodes.Status422UnprocessableEntity, model with { ChangedMeanwhile = true });
        }

        var saved = await modules.Venues.UpdateAsync(staff, settings, ct).ConfigureAwait(false);
        if (saved.IsSuccess)
        {
            return http.SeeOther($"{Address}?feito=ajustes");
        }

        return Page(StatusCodes.Status422UnprocessableEntity, model with { Form = form, Errors = saved.Error!.Details! });
    }

    // Dois toques em "Salvar", ou duas pessoas com a mesma mudança: não há o que avisar. O módulo também tira os espaços do nome.
    private static bool IsInForce(VenueSettings sent, SettingsModel now) => sent with { Name = sent.Name.Trim() } == now.Form.ToSettings();

    private static async Task<IResult> BringBackAsync(HttpContext http, [AsParameters] SettingsModules modules, CancellationToken ct)
    {
        var fields = await http.ReadFieldsAsync().ConfigureAwait(false);
        if (!Guid.TryParse(fields["mediaId"], out var mediaId))
        {
            return http.SeeOther(Address);
        }

        await modules.Catalog.SetBannedAsync(StaffOf(http).Venue, mediaId, banned: false, ct).ConfigureAwait(false);
        return http.SeeOther($"{Address}?feito=musica");
    }

    private static async Task<IResult> ChangePasswordAsync(HttpContext http, [AsParameters] SettingsModules modules, CancellationToken ct)
    {
        // A página pode trazer a senha nova: o navegador não a guarda.
        http.Response.Headers.CacheControl = "no-store";

        // Lida antes da troca: uma falha aqui, depois dela, perderia a senha que ninguém viu.
        var staff = StaffOf(http);
        var model = await modules.ReadAsync(staff.Venue, ct).ConfigureAwait(false);

        var fields = await http.ReadFieldsAsync().ConfigureAwait(false);
        var changed = await modules.Staff
            .ChangePasswordAsync(staff, fields["atual"].ToString(), AccessSession.TokenOf(http.User)!, ct)
            .ConfigureAwait(false);
        if (changed.IsSuccess)
        {
            return Page(StatusCodes.Status200OK, model with { NewPassword = changed.Value });
        }

        var error = changed.Error!;
        var status = error.Type is ErrorType.TooManyRequests ? StatusCodes.Status429TooManyRequests : StatusCodes.Status422UnprocessableEntity;
        return Page(status, model with { PasswordError = error.Message });
    }

    private static async Task<IResult> DisconnectTvAsync(
        HttpContext http, [AsParameters] SettingsModules modules, [FromServices] ILogger<SettingsEndpoints> logger, CancellationToken ct)
    {
        var staff = StaffOf(http);
        await modules.Playback.DisconnectTvAsync(staff.Venue, ct).ConfigureAwait(false);
        LogDisconnectTv(logger, staff.Venue.Value, staff.StaffId, null);
        return http.SeeOther($"{Address}?feito=tv");
    }

    private static RazorComponentResult<SettingsPage> Page(int status, SettingsModel model) => new(new { Model = model }) { StatusCode = status };

    private static StaffIdentity StaffOf(HttpContext http) => http.Features.GetRequiredFeature<StaffIdentity>();
}
