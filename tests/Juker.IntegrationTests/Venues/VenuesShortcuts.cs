using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>O módulo Venues como ele é usado: os comandos pelo executor e as interfaces num escopo por chamada.</summary>
internal static partial class VenuesShortcuts
{
    /// <summary>Roda um comando que tem de dar certo e devolve o que ele mostrou, sem a quebra de linha do fim.</summary>
    public static async Task<string> RunOkAsync(this JukerApiFactory factory, params string[] args)
    {
        var result = await factory.RunAdminAsync(args);
        result.ExitCode.Should().Be(0, "\"{0}\" tem de dar certo. Erros:\n{1}", string.Join(' ', args), result.Error);
        result.Error.Should().BeEmpty();
        return result.Output.TrimEnd();
    }

    /// <summary>Roda o mesmo comando várias vezes no mesmo instante. Todas têm de dar certo; devolve o que cada uma mostrou.</summary>
    public static async Task<IReadOnlyList<string>> RunTogetherAsync(this JukerApiFactory factory, params string[] args)
    {
        const int Runs = 8;
        var ct = TestContext.Current.CancellationToken;

        // Sobe o host antes: pedido por vários ao mesmo tempo, ele subiria uma vez para cada um, com bancos diferentes.
        _ = factory.Services;
        var together = new Rendezvous(Runs);
        return await Task.WhenAll(Enumerable.Range(0, Runs).Select(_ => Task.Run(
            async () =>
            {
                await together.ArriveAsync(ct);
                return await factory.RunOkAsync(args);
            },
            ct)));
    }

    /// <summary>Roda um comando que tem de ser recusado, com saída 1 e sem resultado, e devolve o texto do erro.</summary>
    public static async Task<string> RunRefusedAsync(this JukerApiFactory factory, params string[] args)
    {
        var result = await factory.RunAdminAsync(args);
        result.ExitCode.Should().Be(1, "\"{0}\" tem de ser recusado", string.Join(' ', args));
        result.Output.Should().BeEmpty();
        return result.Error.Trim();
    }

    /// <summary>Cria um bar com as comandas de 1 a 300.</summary>
    public static async Task<VenueInfo> CreateVenueAsync(this JukerApiFactory factory, string slug, string name)
    {
        await factory.RunOkAsync("venue", "--slug", slug, "--name", name, "--comandas", "1-300");
        return (await factory.FindVenueAsync(slug))!;
    }

    /// <summary>Cria uma pessoa da equipe e devolve a senha mostrada.</summary>
    public static async Task<string> CreateStaffAsync(this JukerApiFactory factory, string slug, string userName, string name) =>
        ShownPassword(await factory.RunOkAsync("staff", "--venue", slug, "--user", userName, "--name", name));

    /// <summary>A senha que o comando <c>staff</c> mostrou.</summary>
    public static string ShownPassword(string output)
    {
        var line = PasswordLine().Match(output);
        line.Success.Should().BeTrue("a saída tem de mostrar a senha:\n{0}", output);
        return line.Groups["password"].Value;
    }

    public static Task<VenueInfo?> FindVenueAsync(this JukerApiFactory factory, string slug) =>
        factory.CallAsync((IVenuesModule venues, CancellationToken ct) => venues.FindBySlugAsync(slug, ct));

    public static Task<VenueRules> GetRulesAsync(this JukerApiFactory factory, VenueId venue) =>
        factory.CallAsync((IVenuesModule venues, CancellationToken ct) => venues.GetRulesAsync(venue, ct));

    /// <summary>As regras do bar como a página Ajustes as mostra.</summary>
    public static async Task<VenueSettings> ReadSettingsAsync(this JukerApiFactory factory, string slug)
    {
        var venue = (await factory.FindVenueAsync(slug))!;
        var rules = await factory.GetRulesAsync(venue.Id);
        return new VenueSettings
        {
            Name = venue.Name,
            ComandaMin = rules.ComandaMin,
            ComandaMax = rules.ComandaMax,
            MaxPendingPerComanda = rules.MaxPendingPerComanda,
            MaxVideoMinutes = (int)rules.MaxVideoDuration.TotalMinutes,
            RepeatMinutes = (int)rules.RepeatWindow.TotalMinutes,
            VotesToRemove = rules.VotesToRemove,
            ExternalSearchesPerComanda = rules.ExternalSearchesPerComanda,
            Karaoke = rules.Karaoke,
            Genres = rules.Genres,
            ExternalSongsOfAnyGenre = rules.ExternalSongsOfAnyGenre,
        };
    }

    public static Task<Result> UpdateSettingsAsync(this JukerApiFactory factory, StaffIdentity staff, VenueSettings settings) =>
        factory.CallAsync((IVenuesModule venues, CancellationToken ct) => venues.UpdateAsync(staff, settings, ct));

    /// <summary>A equipe liga ou desliga o karaokê do bar, sem mexer nas outras regras (SPEC-0055).</summary>
    public static async Task SetVenueKaraokeAsync(this JukerApiFactory factory, VenueInfo venue, bool karaoke)
    {
        var settings = await factory.ReadSettingsAsync(venue.Slug);
        (await factory.UpdateSettingsAsync(new StaffIdentity(Guid.NewGuid(), venue.Id, "Ana"), settings with { Karaoke = karaoke }))
            .Error.Should().BeNull();
    }

    /// <summary>A equipe escolhe os gêneros do bar, sem mexer nas outras regras (SPEC-0057).</summary>
    public static async Task SetVenueGenresAsync(
        this JukerApiFactory factory, VenueInfo venue, Genres genres, bool externalSongsOfAnyGenre = false)
    {
        var settings = await factory.ReadSettingsAsync(venue.Slug);
        var chosen = settings with { Genres = genres, ExternalSongsOfAnyGenre = externalSongsOfAnyGenre };
        (await factory.UpdateSettingsAsync(new StaffIdentity(Guid.NewGuid(), venue.Id, "Ana"), chosen)).Error.Should().BeNull();
    }

    public static Task<Result<string>> ChangePasswordAsync(
        this JukerApiFactory factory, StaffIdentity staff, string current, string keepToken) =>
        factory.CallAsync((IStaffAccounts accounts, CancellationToken ct) => accounts.ChangePasswordAsync(staff, current, keepToken, ct));

    public static Task<Result<StaffSession>> SignInAsync(this JukerApiFactory factory, string userName, string password, string network) =>
        factory.CallAsync((IStaffAccounts accounts, CancellationToken ct) => accounts.SignInAsync(userName, password, network, ct));

    /// <summary>Entra com a senha certa e devolve a sessão aberta.</summary>
    public static async Task<StaffSession> OpenSessionAsync(
        this JukerApiFactory factory, string userName, string password, string network = "rede-a")
    {
        var result = await factory.SignInAsync(userName, password, network);
        result.Error.Should().BeNull("a senha de {0} está certa", userName);
        return result.Value;
    }

    /// <summary>Entra com a senha certa num bar com os termos de uso aceitos: a sessão abre o painel.</summary>
    public static async Task<StaffSession> OpenPanelSessionAsync(this JukerApiFactory factory, string userName, string password)
    {
        var session = await factory.OpenSessionAsync(userName, password);
        (await factory.AcceptTermsAsync(session.Staff)).Error.Should().BeNull("{0} aceita os termos pelo bar", userName);
        return session;
    }

    public static Task<VenueTerms> GetTermsAsync(this JukerApiFactory factory, VenueId venue) =>
        factory.CallAsync((IVenuesModule venues, CancellationToken ct) => venues.GetTermsAsync(venue, ct));

    public static Task<Result> AcceptTermsAsync(
        this JukerApiFactory factory, StaffIdentity staff, int version = VenueTerms.CurrentVersion) =>
        factory.CallAsync((IVenuesModule venues, CancellationToken ct) => venues.AcceptTermsAsync(staff, version, ct));

    public static Task<StaffIdentity?> FindSessionAsync(this JukerApiFactory factory, string token) =>
        factory.CallAsync((IStaffAccounts accounts, CancellationToken ct) => accounts.FindSessionAsync(token, ct));

    public static Task SignOutAsync(this JukerApiFactory factory, string token) =>
        factory.CallAsync(async (IStaffAccounts accounts, CancellationToken ct) =>
        {
            await accounts.SignOutAsync(token, ct);
            return true;
        });

    private static async Task<TResult> CallAsync<TService, TResult>(
        this JukerApiFactory factory, Func<TService, CancellationToken, Task<TResult>> call)
        where TService : notnull
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>(), TestContext.Current.CancellationToken);
    }

    [GeneratedRegex(
        "^Senha: (?<password>[a-hjkmnp-z2-9]{4}(-[a-hjkmnp-z2-9]{4}){3})$",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex PasswordLine();
}
