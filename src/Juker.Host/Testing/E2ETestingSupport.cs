using System.Globalization;
using Juker.Host.Testing.Live;
using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Juker.Host.Testing;

/// <summary>
/// Suporte a E2E no host (SPEC-0025, ADR-0013 regras 3 e 4), registrado num único ponto e só no ambiente
/// <see cref="EnvironmentName"/>: <see cref="ControllableTimeProvider"/> no lugar do <see cref="TimeProvider"/> do
/// sistema e a API de controle <c>/_test/*</c>. Em <c>Staging</c> e <c>Production</c> nada disso existe
/// (SPEC-0025:IT-02).
/// </summary>
internal static class E2ETestingSupport
{
    /// <summary>Ambiente em que o suporte a E2E é registrado.</summary>
    public const string EnvironmentName = "E2E";

    /// <summary>Endereço sob o qual ficam todas as rotas de teste, trancado pelo <see cref="TestRoutesGuard"/>.</summary>
    public const string RoutePrefix = "/_test";

    // Um ano: acima disso o relógio passa do que as datas aguentam e a rota daria 500.
    private const double MaxAdvanceSeconds = 31_536_000;

    private const string PingHtml =
        """
        <!doctype html>
        <html lang="pt-BR">
          <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Juker — página de teste</title>
          </head>
          <body>
            <main>
              <h1>Juker</h1>
              <p>Ambiente E2E pronto.</p>
            </main>
          </body>
        </html>
        """;

    /// <summary>Se o host está no ambiente E2E (o único em que este suporte é registrado).</summary>
    public static bool IsE2E(this IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment.IsEnvironment(EnvironmentName);
    }

    /// <summary>Registra o relógio controlável e os serviços da API de teste; recusa um host com endereço público.</summary>
    public static WebApplicationBuilder AddE2ETestingSupport(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!string.IsNullOrWhiteSpace(builder.Configuration["Juker:PublicUrl"]))
        {
            throw new InvalidOperationException("O ambiente E2E não pode ter Juker:PublicUrl: ele abre rotas de teste sem senha.");
        }

        // Substitui qualquer TimeProvider (o AddJukerInfrastructure só registra o do sistema com TryAdd).
        builder.Services.AddSingleton(new ControllableTimeProvider(TimeProvider.System));
        builder.Services.RemoveAll<TimeProvider>();
        builder.Services.AddSingleton<TimeProvider>(services => services.GetRequiredService<ControllableTimeProvider>());

        builder.Services.AddSingleton<LiveSample>();

        return builder;
    }

    /// <summary>
    /// Mapeia <c>/_test/*</c>. Ponto de extensão: as specs seguintes acrescentam aqui os atalhos de pré-condição
    /// (ex.: <c>POST /_test/venues</c> da SPEC-0007), sempre sob o mesmo registro condicional do <c>Program.cs</c>.
    /// </summary>
    public static IEndpointRouteBuilder MapTestEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var test = endpoints.MapGroup(RoutePrefix).AllowAnonymous().ExcludeFromDescription();

        test.MapPost("/clock/advance", AdvanceClock);
        test.MapPost("/cli", RunCommandAsync);
        test.MapPost("/tv", ConnectTvAsync);
        test.MapPost("/requests", AddRequestAsync);
        test.MapGet("/ping", () => TypedResults.Content(PingHtml, "text/html; charset=utf-8"));
        test.MapLiveSample();

        return endpoints;
    }

    private static IResult AdvanceClock(ClockAdvanceRequest request, ControllableTimeProvider clock)
    {
        if (request.Seconds is not (>= 1 and <= MaxAdvanceSeconds))
        {
            return BadRequest("seconds", "Informe de 1 a 31.536.000 segundos.");
        }

        clock.Advance(TimeSpan.FromSeconds(request.Seconds));
        return TypedResults.NoContent();
    }

    // Dentro do servidor, e não num processo à parte: o comando vê o relógio de teste.
    private static async Task<IResult> RunCommandAsync(CommandRequest request, AdminCommandRunner runner, CancellationToken cancellationToken)
    {
        if (request.Args is not { } args)
        {
            return BadRequest("args", "Informe os argumentos do comando.");
        }

        using var input = new StringReader(request.Input ?? "");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = await runner.RunAsync(args, new AdminConsole(input, output, error), cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(new CommandResponse(exitCode, output.ToString(), error.ToString()));
    }

    private static async Task<IResult> ConnectTvAsync(
        TvRequest request, [FromServices] IVenuesModule venues, [FromServices] IPlaybackModule playback, CancellationToken cancellationToken)
    {
        if (request.Slug is not { } slug)
        {
            return BadRequest("slug", "Informe o bar.");
        }

        if (await venues.FindBySlugAsync(slug, cancellationToken).ConfigureAwait(false) is not { } venue)
        {
            return VenueNotFound();
        }

        var session = await playback.ConnectTvAsync(venue.Id, cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(new TvResponse(session.Token));
    }

    private static async Task<IResult> AddRequestAsync(
        SongRequest request,
        [FromServices] IVenuesModule venues,
        [FromServices] ICatalogModule catalog,
        [FromServices] IQueueModule queue,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (request is not { Slug: { } slug, Title: { } title })
        {
            return BadRequest(request.Slug is null ? "slug" : "title", "Informe o bar e o título da música.");
        }

        if (await venues.FindBySlugAsync(slug, cancellationToken).ConfigureAwait(false) is not { } venue)
        {
            return VenueNotFound();
        }

        // A busca devolve até 20 músicas: um título que esteja dentro de mais de 20 outros pode não ser achado.
        var found = await catalog.SearchAsync(venue.Id, title, karaokeOnly: false, countMiss: true, cancellationToken).ConfigureAwait(false);
        MediaItem[] songs = [.. found.Where(media => string.Equals(media.Title, title, StringComparison.Ordinal))];
        if (songs is not [var song])
        {
            return Result.Failure(songs.Length == 0
                ? new Error("MEDIA_NOT_FOUND", "Não há música com esse título.", ErrorType.NotFound)
                : new Error("AMBIGUOUS_TITLE", "Há mais de uma música com esse título.", ErrorType.Conflict)).ToHttpResult();
        }

        var rules = await venues.GetRulesAsync(venue.Id, cancellationToken).ConfigureAwait(false);
        var guest = new GuestIdentity(venue.Id, rules.NightOf(time.GetUtcNow()), request.Comanda, Guid.NewGuid());
        var added = await queue.AddAsync(guest, song.MediaId, cancellationToken).ConfigureAwait(false);
        return added.ToHttpResult(item => TypedResults.Ok(new SongResponse(item.RequestId)));
    }

    private static IResult VenueNotFound() =>
        Result.Failure(new Error("VENUE_NOT_FOUND", "Esse bar não existe.", ErrorType.NotFound)).ToHttpResult();

    private static IResult BadRequest(string field, string message) =>
        Result.Failure(new Error("BAD_REQUEST", "Dados inválidos.", ErrorType.Validation)
        {
            Details = new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] },
        }).ToHttpResult();

    /// <summary>Corpo de <c>POST /_test/clock/advance</c>: <c>{ "seconds": 900 }</c>.</summary>
    internal sealed record ClockAdvanceRequest(double Seconds);

    /// <summary>Corpo de <c>POST /_test/cli</c>: <c>{ "args": ["venue", "--slug", "rock"], "input": "" }</c>.</summary>
    internal sealed record CommandRequest(string[]? Args, string? Input);

    /// <summary>Resposta de <c>POST /_test/cli</c>, também quando o comando sai com 1.</summary>
    internal sealed record CommandResponse(int ExitCode, string Output, string Error);

    /// <summary>Corpo de <c>POST /_test/tv</c>: <c>{ "slug": "rock" }</c>.</summary>
    internal sealed record TvRequest(string? Slug);

    /// <summary>Resposta de <c>POST /_test/tv</c>: o código que vai no cookie da TV.</summary>
    internal sealed record TvResponse(string Token);

    /// <summary>Corpo de <c>POST /_test/requests</c>: <c>{ "slug": "rock", "comanda": 12, "title": "Evidências" }</c>.</summary>
    internal sealed record SongRequest(string? Slug, int Comanda, string? Title);

    /// <summary>Resposta de <c>POST /_test/requests</c>.</summary>
    internal sealed record SongResponse(Guid RequestId);
}
