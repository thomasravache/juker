using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O aviso de privacidade e o contato que ele mostra (SPEC-0024, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class PrivacyPageTests(PostgresFixture db)
{
    private const string ContactKey = "Juker:Contact";

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-03")]
    public async Task O_aviso_traz_as_cinco_partes_o_contato_e_os_dois_links()
    {
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseSetting(ContactKey, "juker@exemplo.com"));
        using var phone = site.Phone();

        var page = (await phone.GetAsync("/privacidade")).ShouldBeOk();

        page.Text.Should().Contain("Aviso de privacidade");
        page.Section("O que guardamos").Should().StartWith(
            "O que guardamos O número da sua comanda, um código aleatório deste aparelho e as músicas pedidas. Não pedimos nome, telefone nem "
            + "e-mail. Por causa do Marco Civil da Internet (art. 15), guardamos também a data, a hora, o endereço de internet e a porta de cada "
            + "acesso, separados do resto.");
        page.Section("Por quanto tempo").Should().StartWith(
            "Por quanto tempo Por até 30 dias, e até mais 30 dias nas cópias de segurança. Os registros de acesso ficam 6 meses. Depois tudo é "
            + "apagado sozinho.");
        page.Section("Quem vê").Should().StartWith(
            "Quem vê Na TV, no painel da equipe e no celular de quem entrou neste bar, cada música aparece com o número da comanda. A equipe vê "
            + "também a hora do pedido e quantos aparelhos pediram pela comanda. O código do aparelho não aparece para ninguém. Os registros de "
            + "acesso só são entregues com ordem da Justiça.");
        page.Section("Como pedir para apagar").Should().StartWith(
            "Como pedir para apagar Diga o nome do bar, a data e o número da comanda. Respondemos em até 15 dias. Contato: juker@exemplo.com");
        WithoutSpaceBeforePeriod(page.Section("YouTube")).Should().StartWith(
            "YouTube Os vídeos e as imagens são do YouTube, que recebe o endereço de internet do seu celular quando as imagens abrem. Valem os "
            + "Termos do YouTube e a Política de Privacidade do Google.");
        page.LinkTo("Termos do YouTube").Should().Be("https://www.youtube.com/t/terms");
        page.LinkTo("Política de Privacidade do Google").Should().Be("https://policies.google.com/privacy");
        page.Cookies.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-04")]
    public async Task Por_quanto_tempo_conta_das_copias_fora_do_servidor_com_os_mesmos_prazos()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        (await phone.GetAsync("/privacidade")).ShouldBeOk().Section("Por quanto tempo").Should()
            .StartWith(
                "Por quanto tempo Por até 30 dias, e até mais 30 dias nas cópias de segurança. Os registros de acesso ficam 6 meses. Depois tudo é "
                + "apagado sozinho.")
            .And.Contain(
                "As cópias que saem do servidor ficam cifradas num serviço de armazenamento fora do Brasil, e só o responsável pelo Juker consegue "
                + "abrir.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-08")]
    public async Task O_que_guardamos_conta_das_buscas_que_nao_acharam_nada()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        (await phone.GetAsync("/privacidade")).ShouldBeOk().Section("O que guardamos").Should()
            .Contain("acesso, separados do resto. Guardamos também, sem saber de quem, as buscas que não acharam nada.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-03")]
    public async Task O_contato_e_texto_livre_e_sai_como_texto()
    {
        const string Contact = "Zé <b>do som</b> & cia, (11) 5555-0100";
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseSetting(ContactKey, Contact));
        using var phone = site.Phone();

        (await phone.GetAsync("/privacidade")).ShouldBeOk().Section("Como pedir para apagar").Should().Contain($"Contato: {Contact}");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-03")]
    public async Task Fora_de_producao_sem_contato_o_aviso_diz_que_falta()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        (await phone.GetAsync("/privacidade")).ShouldBeOk().Section("Como pedir para apagar").Should().Contain("Contato: não configurado");
    }

    [Theory]
    [InlineData("Production", null, true)]
    [InlineData("Production", "", true)]
    [InlineData("Production", "   ", true)]
    [InlineData("Production", "juker@exemplo.com", false)]
    [InlineData("Staging", null, false)]
    [Trait("Spec", "SPEC-0024:IT-03")]
    public async Task So_em_producao_o_host_exige_o_contato_para_subir(string environment, string? contact, bool fails)
    {
        // Dado o host com o resto da configuração certo
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, environment);
        await using var configured = factory.WithWebHostBuilder(builder => builder.UseSetting(ContactKey, contact));

        // Quando ele sobe
        var start = async () =>
        {
            using var client = configured.CreateClient();
            using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);
            return response.StatusCode;
        };

        // Então diz a chave que falta, ou atende
        if (fails)
        {
            await start.Should().ThrowAsync<Exception>().WithMessage("*Falta a configuração Juker:Contact.*");
        }
        else
        {
            (await start()).Should().Be(HttpStatusCode.OK);
        }
    }

    // O leitor põe um espaço no lugar de cada marca, e o ponto final vem depois do link.
    private static string? WithoutSpaceBeforePeriod(string? text) => text?.Replace(" .", ".", StringComparison.Ordinal);
}
