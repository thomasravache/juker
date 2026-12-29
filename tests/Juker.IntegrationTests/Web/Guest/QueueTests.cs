using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>A tela Fila com a fila e a TV de verdade, e o que cada aparelho pode tirar dela (SPEC-0024, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class QueueTests(PostgresFixture db)
{
    private const string Credit = "Vídeos do YouTube";
    private const string AfterOthers = "Toca depois que as outras comandas tiverem a vez.";

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-07")]
    public async Task Dois_aparelhos_da_comanda_veem_os_dois_pedidos_e_cada_um_so_tira_o_proprio()
    {
        // Dado a 7 tocando uma de 4 min, com a TV em 1 min, a 30 esperando com uma de 5 min e um pedido de cada aparelho da 12
        const string Hostile = "<b>Oi</b>";
        await using var site = await GuestSite.OpenAsync(db);
        await site.ImportAsync(
            [new SheetSong("Evidências", "4:00"), new SheetSong("Boate Azul", "5:00"), new SheetSong(Hostile), new SheetSong("Fio de Cabelo")]);
        var playing = await site.RequestAsync(7, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        await tv.PlayAsync(playing.RequestId, seconds: 60);
        await site.RequestAsync(30, "Boate Azul");
        using var one = await site.EnterAsync(12);
        using var other = await site.EnterAsync(12);
        var own = await site.RequestAsync(12, Hostile, one.Device);
        await site.RequestAsync(12, "Fio de Cabelo", other.Device);

        // Quando o aparelho A abre a fila e o trecho
        var page = (await one.GetAsync("/b/rock/fila")).ShouldBeOk();
        var fragment = (await one.GetAsync("/b/rock/fila/trecho")).ShouldBeOk();

        // Então os dois trazem a mesma fila
        foreach (var screen in new[] { page, fragment })
        {
            screen.Section(GuestTexts.Now).Should().ContainAll("Evidências", GuestSite.Artist, "Comanda 7");
            screen.Section(GuestTexts.Mine).Should().Contain("2 de 3 esperando");
            screen.Rows(GuestTexts.Mine).Should().SatisfyRespectively(
                first => first.Should().ContainAll("2ª", Hostile, "Deve tocar em cerca de 8 min.", "Remover").And.NotContain(AfterOthers),
                second => second.Should().ContainAll("3ª", "Fio de Cabelo", AfterOthers).And.NotContainAny("Remover", "Deve tocar"));
            screen.Rows(GuestTexts.Next).Should().HaveCount(3);
            screen.Html.Should().NotContain(Hostile).And.Contain($"/b/rock/pedidos/{own.RequestId}/remover");
        }

        // E o trecho vem sem o resto da página
        fragment.Html.Should().NotContainAny("<html", "<head", "<header", "<nav", "<main", "<script");
        fragment.Text.Should().NotContainAny("Bar do Rock", "Sair", Credit);
        page.Text.Should().ContainAll("Bar do Rock", "Comanda 12", "Sair", Credit).And.Contain(fragment.Text);
        page.Html.Should().Contain("data-live=\"/b/rock/fila/trecho\"").And.Contain("data-every=\"4\"").And.Contain("<nav");

        // E no aparelho B é o contrário
        (await other.GetAsync("/b/rock/fila")).Rows(GuestTexts.Mine).Should().SatisfyRespectively(
            first => first.Should().Contain(Hostile).And.NotContain("Remover"),
            second => second.Should().ContainAll("Fio de Cabelo", "Remover"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-07")]
    public async Task O_novo_so_vale_para_um_pedido_da_comanda_que_espera()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        using var phone = await site.EnterAsync(12);
        var others = await site.RequestAsync(7, "Boate Azul");
        var mine = await site.RequestAsync(12, "Evidências", phone.Device);

        foreach (var address in new[] { "/b/rock/fila", "/b/rock/fila/trecho" })
        {
            (await phone.GetAsync($"{address}?novo={mine.RequestId}")).ShouldBeOk().Text.Should().Contain("Pedido feito! É a 2ª da fila.");
            foreach (var ignored in new[] { $"{others.RequestId}", $"{Guid.NewGuid()}", "abc", "", "%22%3E%3Cb%3E" })
            {
                var page = (await phone.GetAsync($"{address}?novo={ignored}")).ShouldBeOk();
                page.Text.Should().NotContain("Pedido feito!").And.Contain("1 de 3 esperando");
                page.Html.Should().NotContain("\"><b>");
            }
        }

        (await phone.GetAsync($"/b/rock/fila?novo={mine.RequestId}")).Html
            .Should().Contain($"data-live=\"/b/rock/fila/trecho?novo={mine.RequestId}\"", "o aviso continua quando o trecho muda");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-07")]
    public async Task O_que_ja_tocou_aparece_com_a_hora_do_bar()
    {
        // Dado a música da comanda 12 que a TV tocou até o fim, às 19:03
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        var mine = await site.RequestAsync(12, "Evidências", phone.Device);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        site.Factory.Time.Advance(TimeSpan.FromMinutes(3));
        await tv.EndAsync(mine.RequestId);

        var page = (await phone.GetAsync($"/b/rock/fila?novo={mine.RequestId}")).ShouldBeOk();

        page.Rows(GuestTexts.Finished).Should().ContainSingle().Which.Should().Contain("Evidências").And.EndWith("Tocou às 19h03.");
        page.Section(GuestTexts.Mine).Should().EndWith("0 de 3 esperando");
        page.Text.Should().NotContain("Pedido feito!");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-08")]
    public async Task So_o_aparelho_que_pediu_tira_o_pedido_e_ele_nao_vai_para_Ja_passaram()
    {
        // Dado um pedido do aparelho A da comanda 12
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        using var one = await site.EnterAsync(12);
        using var other = await site.EnterAsync(12);
        using var seven = await site.EnterAsync(7);
        var mine = await site.RequestAsync(12, "Evidências", one.Device);
        await site.RequestAsync(7, "Boate Azul", seven.Device);
        var before = await site.ReadQueueAsync();

        // Quando o aparelho B, a comanda 7 e um id que não existe tentam tirar, mesmo dizendo ser o A
        foreach (var (phone, id) in new[] { (other, mine.RequestId), (seven, mine.RequestId), (one, Guid.NewGuid()) })
        {
            var refused = await phone.SendAsync($"/b/rock/pedidos/{id}/remover", ("comanda", 12), ("deviceId", one.Device));

            // Então o pedido "não existe" para eles, e a Fila volta com o erro no alto
            refused.ShouldRefuse(QueueErrors.RequestNotFound.Message).Html.Should().Contain("data-live=\"/b/rock/fila/trecho\"");
            refused.Rows(GuestTexts.Next).Should().HaveCount(2);
            refused.Text.IndexOf(QueueErrors.RequestNotFound.Message, StringComparison.Ordinal)
                .Should().BeLessThan(refused.Text.IndexOf(GuestTexts.Mine, StringComparison.Ordinal));
            (await site.ReadQueueAsync()).Should().Equal(before);
        }

        // E o A tira
        (await one.SendAsync($"/b/rock/pedidos/{mine.RequestId}/remover")).ShouldGoTo("/b/rock/fila");
        (await site.WaitingAsync()).Should().Equal("Boate Azul");
        var page = (await one.GetAsync("/b/rock/fila")).ShouldBeOk();
        page.Section(GuestTexts.Finished).Should().BeNull();
        page.Text.Should().Contain("0 de 3 esperando").And.NotContain("Evidências");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-08")]
    public async Task O_que_ja_toca_nao_sai_e_id_malformado_nao_existe()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        var playing = await site.RequestAsync(12, "Evidências", phone.Device);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var before = await site.ReadQueueAsync();

        (await phone.SendAsync($"/b/rock/pedidos/{playing.RequestId}/remover")).ShouldRefuse(QueueErrors.NotWaiting.Message);
        (await phone.SendAsync("/b/rock/pedidos/abc/remover")).Status.Should().Be(HttpStatusCode.NotFound);

        (await site.ReadQueueAsync()).Should().Equal(before);
    }

    // Saindo antes, como na tela, ou mandando a comanda nova direto, como quem voltou para a página de entrar.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0024:IT-08")]
    public async Task Trocar_de_numero_tira_da_fila_so_o_que_este_aparelho_pediu_com_o_antigo(bool leavesFirst)
    {
        // Dado, na 12, uma música do aparelho A tocando e, esperando, duas do A e uma do B; e a 7 com uma
        await using var site = await GuestSite.OpenAsync(db);
        string[] fromOne = ["A toca", "A espera 1", "A espera 2"];
        await site.AddSongsAsync([.. fromOne, "B espera", "B depois 1", "B depois 2", "A na 13 1", "A na 13 2", "A na 13 3", "Da 7"]);
        using var one = await site.EnterAsync(12);
        using var other = await site.EnterAsync(12);
        using var tv = await site.ConnectTvAsync();
        var playing = await site.RequestAsync(12, fromOne[0], one.Device);
        await tv.IdleAsync();
        await site.RequestAsync(12, fromOne[1], one.Device);
        await site.RequestAsync(12, fromOne[2], one.Device);
        await site.RequestAsync(12, "B espera", other.Device);
        await site.RequestAsync(7, "Da 7");
        var device = one.Device;

        // Quando o A erra o código como 13, nada sai; quando ele entra como 13, saem as duas dele
        if (leavesFirst)
        {
            (await one.SendAsync("/b/rock/sair")).ShouldGoTo("/b/rock");
        }

        (await one.SendAsync("/b/rock", ("comanda", 13), ("codigo", "xxxx"))).Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await site.WaitingAsync()).Should().Equal("A espera 1", "A espera 2", "B espera", "Da 7");
        await site.EnterAsync(one, 13);
        one.Device.Should().Be(device);
        (await site.WaitingAsync()).Should().Equal("B espera", "Da 7");
        (await site.QueueAsync()).Now!.RequestId.Should().Be(playing.RequestId, "a que toca continua");

        // E o B pede mais duas pela 12 e o A, três pela 13
        foreach (var (phone, title) in new[] { (other, "B depois 1"), (other, "B depois 2"), (one, "A na 13 1"), (one, "A na 13 2"), (one, "A na 13 3") })
        {
            var asked = await phone.SendAsync("/b/rock/pedidos", ("mediaId", (await site.SongAsync(title)).MediaId));
            asked.Status.Should().Be(HttpStatusCode.SeeOther, "{0} tem de entrar. A tela diz: {1}", title, asked.Text);
        }

        var waiting = (await site.QueueAsync()).Next;
        waiting.Where(item => item.Comanda == 12).Should().HaveCount(3).And.OnlyContain(item => item.DeviceId == other.Device);
        waiting.Where(item => item.Comanda == 13).Should().HaveCount(3).And.OnlyContain(item => item.DeviceId == device);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-08")]
    public async Task Entrar_de_novo_com_o_mesmo_numero_nao_tira_nada()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        await site.RequestAsync(12, "Evidências", phone.Device);
        var before = await site.ReadQueueAsync();

        (await phone.SendAsync("/b/rock/sair")).ShouldGoTo("/b/rock");
        await site.EnterAsync(phone, 12);

        (await site.ReadQueueAsync()).Should().Equal(before);
        (await phone.GetAsync("/b/rock/fila")).Rows(GuestTexts.Mine).Should().ContainSingle().Which.Should().ContainAll("Evidências", "Remover");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-09")]
    public async Task Comanda_bloqueada_so_assiste_ate_a_equipe_desbloquear()
    {
        // Dado a comanda 12 dentro do bar e bloqueada, com a fila andando sem ela
        var blocked = QueueErrors.ComandaBlocked.Message;
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências", "Boate Azul"], house: ["Tempo Perdido"]);
        using var phone = await site.EnterAsync(12);
        await site.RequestAsync(7, "Boate Azul");
        await site.BlockAsync(12);

        // Quando ela abre as telas, então vê o motivo e nada para pedir nem para sair
        await ShouldOnlyWatchAsync(phone, blocked);

        // E sair é recusado, com a sessão no lugar
        var refused = await phone.SendAsync("/b/rock/sair");
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts.Should().BeEmpty();
        refused.Text.Should().Contain(blocked, "a faixa da Fila diz o motivo");
        refused.Html.Should().Contain("data-live=\"/b/rock/fila/trecho\"");
        refused.Cookies.Should().BeEmpty();
        (await site.WhoIsAsync(phone.Session))!.Comanda.Should().Be(12);

        // E outro aparelho entra com ela e também só assiste
        using var other = await site.EnterAsync(12);
        await ShouldOnlyWatchAsync(other, blocked);

        // E, desbloqueada, volta a poder pedir e sair
        await site.UnblockAsync(12);
        (await phone.GetAsync("/b/rock/buscar?q=evidencias")).Buttons.Should().Contain("Pedir").And.Contain("Sair");
        (await phone.SendAsync("/b/rock/sair")).ShouldGoTo("/b/rock");
    }

    private static async Task ShouldOnlyWatchAsync(GuestPhone phone, string blocked)
    {
        foreach (var address in new[] { "/b/rock/buscar", "/b/rock/buscar?q=evidencias", "/b/rock/fila", "/b/rock/fila/trecho" })
        {
            var page = (await phone.GetAsync(address)).ShouldBeOk();
            page.Text.Should().Contain(blocked, "é o que {0} diz", address);
            page.Buttons.Should().NotContain("Pedir").And.NotContain("Sair").And.NotContain("Remover");
        }

        var queue = await phone.GetAsync("/b/rock/fila");
        queue.Section(GuestTexts.Mine).Should().BeNull();
        queue.Rows(GuestTexts.Next).Should().ContainSingle().Which.Should().Contain("Boate Azul");
    }
}
