using Juker.Host;
using Juker.Host.Cli;
using Juker.Host.Diagnostics;
using Juker.Host.Errors;
using Juker.Host.Security;
using Juker.Host.Testing;
using Juker.Infrastructure;
using Juker.Web;

var builder = WebApplication.CreateBuilder(args);

// ValidateOnBuild desligado também em Development, onde o .NET o liga sozinho: os módulos entram um por vez e o host
// precisa subir sem os que faltam. A SPEC-0036 liga de volta.
builder.Host.UseDefaultServiceProvider((context, options) =>
{
    options.ValidateScopes = context.HostingEnvironment.IsDevelopment();
    options.ValidateOnBuild = false;
});

builder.AddServiceDefaults();

// Postgres do AppHost (connection string "juker"); inclui o health check usado por /health/ready.
builder.AddNpgsqlDataSource("juker");

builder.Services.AddJukerInfrastructure(builder.Configuration);
builder.Services.AddJukerErrors();
builder.Services.AddJukerModules(builder.Configuration);
builder.AddJukerSecurity();
builder.Services.AddJukerWeb();

// Suporte a E2E (relógio controlável e /_test/*): só no ambiente E2E, num único ponto (SPEC-0025, ADR-0013).
var e2e = builder.Environment.IsE2E();
if (e2e)
{
    builder.AddE2ETestingSupport();
}

// Nestes ambientes o host roda do build, sem publicar. Sem a primeira linha, o arquivo de wwwroot sai com o corpo vazio; sem
// a segunda, o ASP.NET troca todo Cache-Control por no-cache e cria uma rota para arquivo novo, sem AllowAnonymous.
if (e2e || builder.Environment.IsEnvironment("Testing"))
{
    builder.WebHost.UseStaticWebAssets();
    builder.Configuration["ReloadStaticAssetsAtRuntime"] = "false";
}

var app = builder.Build();

if (AdminCli.IsRequested(args))
{
    return await AdminCli.RunAsync(app, args).ConfigureAwait(false);
}

await app.PrepareDatabaseAsync().ConfigureAwait(false);

app.UseJukerErrors();
if (e2e)
{
    app.UseTestRoutesGuard();
}

app.UseJukerSecurity();

app.MapStaticAssets().AllowAnonymous().KeepFontsForAYear();
app.MapDefaultEndpoints();
app.MapDiagnosticsEndpoints(app.Environment);
app.MapJukerModules();

if (e2e)
{
    app.MapTestEndpoints();
}

app.MapJukerWeb();

await app.RunAsync().ConfigureAwait(false);
return 0;
