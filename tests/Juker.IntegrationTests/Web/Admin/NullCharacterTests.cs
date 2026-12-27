using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O caractere nulo, que o Postgres não guarda e o ASP.NET não lê, nas ações da tela "Agora" (SPEC-0040).</summary>
[Trait("Category", "Integration")]
public sealed class NullCharacterTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0040:IT-03")]
    public async Task Acao_do_Agora_com_caractere_nulo_nao_muda_nada_e_sem_ele_muda()
    {
        // Dado uma música tocando, duas esperando, uma vetada, a comanda 30 bloqueada e o YouTube ligado
        using var youtube = new ScriptedYouTube();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido", "Zombie"]);
        var zombie = await site.SongAsync("Zombie");
        await site.Factory.SetBannedAsync(site.Rock, zombie.MediaId, banned: true);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        await site.RequestAsync(7, "Boate Azul");
        var waiting = await site.RequestAsync(41, "Tempo Perdido");
        await BlockAsync(site, 30);
        using var ana = await site.EnterAsync();
        (string Path, (string Name, object Value)[] Fields)[] actions =
        [
            ("/admin/vetar", [("mediaId", waiting.Media.MediaId), ("requestId", waiting.RequestId)]),
            ("/admin/vetar/desfazer", [("mediaId", zombie.MediaId)]),
            ("/admin/pular", [("requestId", playing.RequestId)]),
            ("/admin/bloquear", [("comanda", 55)]),
            ("/admin/desbloquear", [("comanda", 30)]),
            ("/admin/youtube", [("aceitar", "0")]),
            ("/admin/pedidos", [("aceitar", "0")]),
        ];

        // Quando cada formulário chega com o caractere no fim de um valor que vale, então a ação não faz nada
        var before = await ReadAsync(site);
        foreach (var (path, fields) in actions)
        {
            var answer = await ana.SendAsync(path, [.. fields.Select(field => (field.Name, (object)$"{field.Value}\0"))]);
            answer.Status.Should().BeOneOf([HttpStatusCode.SeeOther, HttpStatusCode.UnprocessableEntity], "foi para {0}", path);
            (await ReadAsync(site)).Should().Equal(before, "{0} não pode mudar nada", path);
        }

        // E o mesmo formulário sem ele muda, um de cada vez
        foreach (var (path, fields) in actions)
        {
            before = await ReadAsync(site);
            (await ana.SendAsync(path, fields)).Status.Should().Be(HttpStatusCode.SeeOther, "{0} dá certo", path);
            (await ReadAsync(site)).Should().NotEqual(before, "{0} muda alguma coisa", path);
        }
    }

    private static async Task<IReadOnlyList<string>> ReadAsync(AdminSite site) =>
        [.. await site.ReadStateAsync(site.Rock), $"aceita do YouTube: {await site.Factory.IsExternalEnabledAsync(site.Rock)}"];

    private static async Task BlockAsync(AdminSite site, int comanda)
    {
        await using var scope = site.Factory.Services.CreateAsyncScope();
        var blocks = scope.ServiceProvider.GetRequiredService<IComandaBlocks>();
        (await blocks.BlockAsync(site.Rock.Id, comanda, TestContext.Current.CancellationToken)).Error.Should().BeNull();
    }
}
