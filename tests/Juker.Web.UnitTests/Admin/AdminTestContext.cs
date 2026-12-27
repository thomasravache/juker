using Bunit;
using Juker.Modules.Catalog.Contracts;
using Juker.Web.Admin;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Web.UnitTests.Admin;

/// <summary>Desenha a tela "Agora" e o trecho ao vivo dela, que são só função do modelo.</summary>
public abstract class AdminTestContext : BunitContext
{
    protected AdminTestContext() => Services.AddSingleton(AdminAssets.Links());

    /// <summary>Só o trecho, como <c>/admin/trecho</c> o devolve.</summary>
    private protected Panel DrawFragment(NowModel model) =>
        Panel.Of(Render<NowFragment>(parameters => parameters.Add(fragment => fragment.Model, model)));

    /// <summary>A página inteira, com o trecho dentro.</summary>
    private protected Panel DrawPage(NowModel model, string? error = null, MediaItem? banned = null, DateTimeOffset? oldestCheck = null) =>
        Panel.Of(Render<NowPage>(parameters => parameters
            .Add(page => page.VenueName, "Bar do Rock")
            .Add(page => page.Model, model)
            .Add(page => page.Error, error)
            .Add(page => page.Banned, banned)
            .Add(page => page.OldestCheck, oldestCheck)));
}
