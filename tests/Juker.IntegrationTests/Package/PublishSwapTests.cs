using System.Runtime.Versioning;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>publicar-app</c> trocando a versão no ar: a que sobe, a que não sobe, a volta e o azar no meio.</summary>
[Trait("Category", "Integration")]
[Collection(PublishServerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class PublishSwapTests(SharedPublishServer shared)
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string First = SharedPublishServer.First;
    private const string NoPrevious = "Não há versão anterior.";
    private const string NoneReady = "Nenhuma versão ficou pronta. Entre no servidor.";
    private const string CutInTheMiddle = "A última troca foi cortada no meio. Publique de novo, ou use voltar.";
    private const string NotNewer = "Essa versão não é mais nova que a última. Publique de novo, com outro número, ou use voltar.";

    // O Compose aceita o arquivo, e o Docker não consegue criar o contêiner.
    private const string ComposeThatDoesNotStart = "sed -i 's|^    read_only: true$|&\\n    runtime: nao-existe|' compose.yaml; grep -q nao-existe compose.yaml";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private PublishServer Server => shared.Server;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Versao_assinada_entra_no_ar_com_os_arquivos_dela_e_sem_tocar_no_que_e_do_servidor()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // Dado uma linha no banco, e uma versão que troca, tira e acrescenta arquivos, até os que são do servidor
        await shared.SqlAsync("drop table if exists prova; create table prova (texto text); insert into prova values ('de antes')", Cancellation);
        await Server.ShellAsync(
            """
            versao v1.9.0 '
              git rm -q --cached ../README.md; git rm -q servidor/conferir-servidor.sh
              mkdir novo; echo novo > novo/arquivo; printf "#!/bin/sh\n" > novo/programa; chmod 755 novo/programa
              mkdir -p copias; echo intruso > .env; echo intruso > .versao-anterior; echo intruso > copias/juker-intruso.dump
              echo "echo intruso" >> servidor/porteiro.sh; echo "echo intruso" >> servidor/publicar-app.sh; echo intruso > servidor/assinantes'
            """,
            Cancellation);
        var untouched = await shared.UntouchedAsync(Cancellation);
        var database = await RunOfAsync("postgres");

        // Quando ela é publicada
        await Server.ShellAsync("vigiar", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.9.0", 0, "Versão v1.9.0 no ar.", Cancellation);

        // Então ela responde, com os arquivos dela, e o outro site não caiu
        await ShouldNotHaveDroppedTheOtherSiteAsync();
        await shared.ShouldBeOnAirAsync("v1.9.0", Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: v1.9.0. Anterior: {First}.", Cancellation);

        // E os dados, o .env, as cópias, quem assina, a chave do GitHub e os dois programas são os de antes
        (await shared.SqlAsync("select texto from prova", Cancellation)).Should().Be("de antes");
        (await shared.UntouchedAsync(Cancellation)).Should().Equal(untouched);
        (await RunOfAsync("postgres")).Should().Be(database, "o banco não reinicia");
        (await Server.ShellAsync("ls -A $pasta/copias; test ! -s $pasta/.versao-anterior", Cancellation))
            .Should().MatchRegex(@"(?m)^juker-\d{4}-\d{2}-\d{2}-", "há uma cópia do banco, de antes da troca").And.NotContain("intruso");
        (await Server.LinesAsync("imagens", Cancellation)).Should().BeEquivalentTo(await shared.ImagesOfAsync(Cancellation, First, "v1.9.0"));

        // Quando entra outra, de número maior e não de texto maior, então só ficam as imagens das duas últimas
        await Server.ShellAsync("versao v1.10.0", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.10.0", 0, "Versão v1.10.0 no ar.", Cancellation);
        await shared.ShouldBeOnAirAsync("v1.10.0", Cancellation);
        (await Server.LinesAsync("imagens", Cancellation)).Should().BeEquivalentTo(await shared.ImagesOfAsync(Cancellation, "v1.9.0", "v1.10.0"));
        await shared.ShouldAnswerAsync("situacao", 0, "No ar: v1.10.0. Anterior: v1.9.0.", Cancellation);

        // E a que já está no ar não é trocada de novo
        var run = await RunOfAsync("juker");
        await shared.ShouldAnswerAsync("publicar v1.10.0", 0, "A versão v1.10.0 já está no ar.", Cancellation);
        (await RunOfAsync("juker")).Should().Be(run);

        // Nem uma assinada com número menor, embora maior como texto
        await Server.ShellAsync("versao v1.9.1", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.9.1", 1, NotNewer, Cancellation);
        (await RunOfAsync("juker")).Should().Be(run);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Versao_que_nunca_fica_pronta_devolve_a_de_antes_e_so_o_root_le_o_que_houve()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 'echo so-dela > so-dela; git rm -q preparar.sh'; touch /chave/quebrada-v1.1.0", Cancellation);

        // Quando ela é publicada, então a de antes responde de novo, com os arquivos dela, e o outro site não cai
        await Server.ShellAsync("vigiar", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 3, $"A versão v1.1.0 não ficou pronta. Continua no ar a {First}.", Cancellation);
        await ShouldNotHaveDroppedTheOtherSiteAsync();
        await shared.ShouldBeOnAirAsync(First, Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: {First}. Não há anterior.", Cancellation);

        // E a assinatura já valeu a troca dela: consertada a causa, só com outro número
        await Server.ShellAsync("rm /chave/quebrada-v1.1.0", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 1, NotNewer, Cancellation);

        // E o servidor guardou o que houve, sem nenhum segredo, só para o root
        await Server.ShellAsync("versao v1.2.0 'echo \"  torto: [\" >> compose.yaml'", Cancellation);
        await Server.AskAsync("publicar v1.2.0", Cancellation);
        var log = await Server.ShellAsync("grep -rh '' /var/log/publicar-app", Cancellation);
        log.Should().Contain("v1.1.0").And.NotContain(shared.DatabasePassword).And.NotContain(SharedPublishServer.Secret);
        foreach (var account in (string[])["ana", "publicador"])
        {
            (await Server.RunAsync($"runuser -u {account} -- grep -rqs '' /var/log/publicar-app", Cancellation))
                .ExitCode.Should().NotBe(0, "a conta {0} não lê o registro", account);
        }

        // E o que passou de 30 dias sai na publicação seguinte
        await Server.ShellAsync("find /var/log/publicar-app -type f -exec touch -d '31 days ago' {} +; versao v1.3.0 \"sed -i '/^  torto: /d' compose.yaml\"", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.3.0", 0, "Versão v1.3.0 no ar.", Cancellation);
        (await Server.ShellAsync("find /var/log/publicar-app -type f -mtime +29", Cancellation)).Should().BeEmpty();
        (await Server.ShellAsync("find /var/log/publicar-app -type f", Cancellation)).Should().NotBeEmpty();
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Compose_que_nao_sobe_devolve_o_Juker_de_verdade_com_os_dados()
    {
        // Dado o Juker de verdade no ar, com a espera de um servidor de verdade
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await using var juker = await JukerImage.BuildAsync(Cancellation);
        await Server.CopyInAsync(juker.Archive, "/tmp/juker.tar.gz", Cancellation);
        await Server.ShellAsync(
            $"""
            docker load -q -i /tmp/juker.tar.gz; rm /tmp/juker.tar.gz
            docker tag {JukerImage.Name} "$imagem_do_app:juker"; docker image rm {JukerImage.Name}
            imagem="$(enviar_imagem juker)"
            commit="$(mudar v2.0.0 'sed -i "s/JUKER_WAIT_SECONDS:-3/JUKER_WAIT_SECONDS:-90/" comum.bash')"
            assinar v2.0.0 "$commit" "$imagem"
            """,
            Cancellation);
        await shared.ShouldAnswerAsync("publicar v2.0.0", 0, "Versão v2.0.0 no ar.", Cancellation);
        await ShouldBeTheRealJukerAsync();
        await shared.SqlAsync("drop table if exists prova; create table prova (texto text); insert into prova values ('de verdade')", Cancellation);

        // Quando entra uma que o Docker não consegue subir
        await Server.ShellAsync($"versao v2.1.0 \"{ComposeThatDoesNotStart.Replace("$", "\\$", StringComparison.Ordinal)}\"", Cancellation);
        await Server.ShellAsync("vigiar", Cancellation);
        await shared.ShouldAnswerAsync("publicar v2.1.0", 3, "A versão v2.1.0 não ficou pronta. Continua no ar a v2.0.0.", Cancellation);

        // Então o Juker responde de novo, com os arquivos e os dados dele, e o outro site não caiu
        await ShouldNotHaveDroppedTheOtherSiteAsync();
        await ShouldBeTheRealJukerAsync();
        (await shared.SqlAsync("select texto from prova", Cancellation)).Should().Be("de verdade");

        async Task ShouldBeTheRealJukerAsync()
        {
            (await Server.ShellAsync("pagina", Cancellation)).Should().Contain("Juker").And.EndWith("\nv2.0.0").And.NotContain("sou a ");
            await Server.ShellAsync("(cd $pasta && docker compose exec -T caddy wget -q -O /dev/null http://juker:8080/health/ready < /dev/null)", Cancellation);
            await shared.ShouldHaveFilesOfAsync("v2.0.0", Cancellation);
        }
    }

    [Theory(Timeout = TestTimeoutMilliseconds)]
    [InlineData("não fica pronta")]
    [InlineData("sai com o voltar")]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Servico_a_mais_de_uma_versao_some_com_ela_e_nada_mais_e_refeito(string end)
    {
        // Dado uma versão que traz um serviço a mais, e um contêiner de outro app no mesmo servidor
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 servico_a_mais; subir_vizinho", Cancellation);
        try
        {
            var back = end is "sai com o voltar";
            if (back)
            {
                await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);
                (await Server.LinesAsync("servicos", Cancellation)).Should().Equal("ajudante", "caddy", "juker", "postgres");
            }

            var (database, neighbour) = (await RunOfAsync("postgres"), await RunOfAsync("outro", "outro"));
            await Server.ShellAsync("anotar_criados", Cancellation);

            // Quando ela sai do ar
            if (back)
            {
                await shared.ShouldAnswerAsync("voltar", 0, $"Versão {First} no ar.", Cancellation);
            }
            else
            {
                await Server.ShellAsync("touch /chave/quebrada-v1.1.0", Cancellation);
                await shared.ShouldAnswerAsync("publicar v1.1.0", 3, $"A versão v1.1.0 não ficou pronta. Continua no ar a {First}.", Cancellation);
            }

            // Então o serviço dela foi embora, e a de antes responde
            var created = await Server.LinesAsync("cat /criados", Cancellation);
            created.Contains("ajudante", StringComparer.Ordinal).Should().Be(!back, "a versão que não fica pronta chega a criar o serviço, e o voltar não");
            (await Server.LinesAsync("servicos", Cancellation)).Should().Equal(["caddy", "juker", "postgres"], "o serviço a mais era só da v1.1.0");
            await shared.ShouldBeOnAirAsync(First, Cancellation);

            // E o Juker só foi refeito uma vez para cada imagem que entrou, e o banco e o outro app, nenhuma
            created.Count(service => service is "juker").Should().Be(back ? 1 : 2);
            (await RunOfAsync("postgres")).Should().Be(database, "o banco não reinicia");
            (await RunOfAsync("outro", "outro")).Should().Be(neighbour, "o outro app não é tocado");
        }
        finally
        {
            await Server.ShellAsync("tirar_vizinho", CancellationToken.None);
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Versao_que_estraga_a_saude_do_banco_devolve_a_de_antes_com_o_banco_saudavel()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 banco_torto", Cancellation);

        await shared.ShouldAnswerAsync("publicar v1.1.0", 3, $"A versão v1.1.0 não ficou pronta. Continua no ar a {First}.", Cancellation);

        // Então o banco também voltou a ser o da versão que está no ar
        await shared.ShouldBeOnAirAsync(First, Cancellation);
        (await Server.ShellAsync("docker inspect --format '{{.State.Health.Status}}' juker-postgres-1", Cancellation)).Should().Be("healthy");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Com_a_anterior_tambem_quebrada_a_saida_e_4_e_a_proxima_boa_conserta()
    {
        // Dado uma versão ruim, e a do ar, que também não responde mais quando reinicia
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync($"versao v1.1.0; versao v1.2.0; touch /chave/quebrada-v1.1.0 /chave/quebrada-{First}; vigiar", Cancellation);

        await shared.ShouldAnswerAsync("publicar v1.1.0", 4, NoneReady, Cancellation);
        await ShouldNotHaveDroppedTheOtherSiteAsync();

        // Quando entra uma boa, então ela fica no ar
        await shared.ShouldAnswerAsync("publicar v1.2.0", 0, "Versão v1.2.0 no ar.", Cancellation);
        await shared.ShouldBeOnAirAsync("v1.2.0", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Primeira_versao_que_nao_fica_pronta_nunca_vira_a_anterior()
    {
        // Dado um servidor em que nada foi publicado
        await shared.EmptyAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.0.0; versao v1.1.0; touch /chave/quebrada-v1.0.0", Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, "Nada no ar ainda.", Cancellation);
        await shared.ShouldAnswerAsync("voltar", 1, NoPrevious, Cancellation);

        // Quando a primeira não fica pronta, e a segunda, sim
        await shared.ShouldAnswerAsync("publicar v1.0.0", 4, NoneReady, Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);

        // Então não há para onde voltar
        await shared.ShouldAnswerAsync("situacao", 0, "No ar: v1.1.0. Não há anterior.", Cancellation);
        await shared.ShouldAnswerAsync("voltar", 1, NoPrevious, Cancellation);
        await shared.ShouldBeOnAirAsync("v1.1.0", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Primeira_versao_com_o_banco_torto_e_consertada_pela_seguinte_sem_perder_os_dados()
    {
        // Dado um servidor em que nada foi publicado, com um volume de dados que já existia
        await shared.EmptyAsync(TestContext.Current.CancellationToken);
        const string Mark = "$(docker volume inspect --format '{{.Mountpoint}}' juker_banco)/marca-do-teste";
        await Server.ShellAsync($"versao v1.0.0 banco_torto; versao v1.0.1 compose_de_antes; touch \"{Mark}\"", Cancellation);

        // Quando a primeira sobe um banco que nunca fica saudável
        await shared.ShouldAnswerAsync("publicar v1.0.0", 4, NoneReady, Cancellation);

        // Então a corrigida entra no ar, com o mesmo volume
        await shared.ShouldAnswerAsync("publicar v1.0.1", 0, "Versão v1.0.1 no ar.", Cancellation);
        await shared.ShouldBeOnAirAsync("v1.0.1", Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, "No ar: v1.0.1. Não há anterior.", Cancellation);
        await Server.ShellAsync($"rm \"{Mark}\"", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Voltar_so_vale_uma_vez_e_a_que_saiu_so_entra_com_numero_novo()
    {
        // Dado duas publicações, e depois o GitHub e o registro de imagens fora do ar
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 'echo so-dela > so-dela; git rm -q preparar.sh'", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);
        await shared.ShouldAnswerAsync($"publicar {First}", 1, NotNewer, Cancellation);
        await Server.ShellAsync("mv /github /fora; docker stop registro; vigiar", Cancellation);
        var untouched = await shared.UntouchedAsync(Cancellation);

        // Quando a pessoa volta, no próprio servidor, então a de antes está no ar, com os arquivos dela
        ScriptResult back;
        try
        {
            back = await Server.RunAsync("sudo publicar-app juker voltar", Cancellation);
        }
        finally
        {
            await Server.ShellAsync("mv /fora /github; docker start registro", CancellationToken.None);
        }

        await shared.ShouldBeAsync(back, "voltar", 0, $"Versão {First} no ar.", Cancellation);
        await ShouldNotHaveDroppedTheOtherSiteAsync();
        await shared.ShouldBeOnAirAsync(First, Cancellation);
        (await shared.UntouchedAsync(Cancellation)).Should().Equal(untouched);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: {First}. Não há anterior.", Cancellation);

        // E nem voltando de novo, nem pelo nome dela, a que saiu entra
        var run = await RunOfAsync("juker");
        await shared.ShouldAnswerAsync("voltar", 1, NoPrevious, Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 1, NotNewer, Cancellation);
        await shared.ShouldAnswerAsync($"publicar {First}", 0, $"A versão {First} já está no ar.", Cancellation);
        (await RunOfAsync("juker")).Should().Be(run);

        // Mas o mesmo código e a mesma imagem entram com o número seguinte, assinado
        await Server.ShellAsync(
            """assinar v1.2.0 "$(git -C "$github" rev-parse 'v1.1.0^{commit}')" "$(git -C "$github" cat-file tag v1.1.0 | sed -n 's/^imagem: //p')" """, Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.2.0", 0, "Versão v1.2.0 no ar.", Cancellation);
        (await Server.LinesAsync("pagina", Cancellation)).Should().Equal("sou a v1.1.0", "v1.1.0");
        await shared.ShouldHaveFilesOfAsync("v1.2.0", Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: v1.2.0. Anterior: {First}.", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Voltar_depois_de_uma_que_nao_subiu_poe_a_anterior_e_nao_a_que_falhou()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0; versao v1.2.0 'echo ruim > ruim'; touch /chave/quebrada-v1.2.0", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.2.0", 3, "A versão v1.2.0 não ficou pronta. Continua no ar a v1.1.0.", Cancellation);
        await shared.ShouldBeOnAirAsync("v1.1.0", Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: v1.1.0. Anterior: {First}.", Cancellation);

        await shared.ShouldAnswerAsync("voltar", 0, $"Versão {First} no ar.", Cancellation);

        await shared.ShouldBeOnAirAsync(First, Cancellation);
        await shared.ShouldAnswerAsync("voltar", 1, NoPrevious, Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Voltar_para_uma_que_nao_fica_mais_pronta_deixa_a_de_agora_no_ar()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 'echo so-dela > so-dela'", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);
        await Server.ShellAsync($"touch /chave/quebrada-{First}", Cancellation);

        await shared.ShouldAnswerAsync("voltar", 3, $"A versão {First} não ficou pronta. Continua no ar a v1.1.0.", Cancellation);

        await shared.ShouldBeOnAirAsync("v1.1.0", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Voltar_com_o_site_de_outro_app_torto_poe_a_anterior_no_ar_e_avisa_no_registro()
    {
        // Dado duas versões, cada uma com o site dela, e depois um erro no arquivo de outro app: a entrada não recarrega
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0; versao v1.2.0", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);
        await Server.ShellAsync("estragar_exemplo; vigiar", Cancellation);

        // Quando a pessoa volta, então a de antes responde, e o que houve com a entrada fica no registro
        await shared.ShouldAnswerAsync("voltar", 0, $"Versão {First} no ar.", Cancellation);
        await ShouldWarnAboutTheEdgeAsync();
        (await Server.LinesAsync("pagina", Cancellation))[0].Should().Be($"sou a {First}");
        await shared.ShouldHaveFilesOfAsync(First, Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: {First}. Não há anterior.", Cancellation);

        // E uma versão nova continua recusada, antes da troca
        var run = await RunOfAsync("juker");
        await shared.ShouldAnswerAsync("publicar v1.2.0", 1, "Os arquivos dessa versão têm um erro. Nada mudou.", Cancellation);
        (await RunOfAsync("juker")).Should().Be(run);
        await ShouldNotHaveDroppedTheOtherSiteAsync();

        // Quando alguém conserta o arquivo e recarrega a entrada, então ela tem o site da que está no ar
        await Server.ShellAsync("consertar_exemplo", Cancellation);
        await shared.ShouldBeOnAirAsync(First, Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Versao_que_nao_fica_pronta_devolve_a_de_antes_mesmo_com_o_site_de_outro_app_torto()
    {
        // Dado uma versão ruim que já passou na conferência, e só então o erro no arquivo de outro app
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync(
            "versao v1.1.0; touch /chave/quebrada-v1.1.0 /parar/antes; vigiar; pedir_ao_lado 'publicar v1.1.0'; esperar_parada antes; estragar_exemplo",
            Cancellation);

        await Server.ShellAsync("rm /parar/antes; ate 'a publicação terminar' grep -q '^saiu com' /tmp/ao-lado", Cancellation);

        // Então a volta vale, e o que houve com a entrada fica no registro
        (await Server.ShellAsync("cat /tmp/ao-lado", Cancellation))
            .Should().Be($"A versão v1.1.0 não ficou pronta. Continua no ar a {First}.\nsaiu com 3");
        await ShouldWarnAboutTheEdgeAsync();
        await ShouldNotHaveDroppedTheOtherSiteAsync();
        await shared.ShouldBeOnAirAsync(First, Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: {First}. Não há anterior.", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Falta_luz_antes_de_a_entrada_ler_o_site_novo_e_a_seguinte_com_o_mesmo_site_o_poe()
    {
        // Dado uma publicação morta com o site novo já na pasta da entrada, que ainda serve o de antes
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0; versao v1.2.0 'git checkout -q v1.1.0 -- site.caddy'", Cancellation);
        await PowerLossAsync("site", "publicar v1.1.0");
        (await Server.ShellAsync("grep '^header X-Versao' /srv/apps/entrada/sites/juker/site.caddy", Cancellation)).Should().Be("header X-Versao v1.1.0");
        (await Server.LinesAsync("pagina", Cancellation)).Should().Equal("sou a v1.1.0", First);

        // Quando entra outra com esse mesmo site, então a entrada o serve
        await shared.ShouldAnswerAsync("publicar v1.2.0", 0, "Versão v1.2.0 no ar.", Cancellation);
        (await Server.LinesAsync("pagina", Cancellation)).Should().Equal("sou a v1.2.0", "v1.1.0");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Conexao_que_cai_no_meio_da_troca_nao_a_interrompe()
    {
        // Dado um pedido por SSH, parado na espera pela versão nova
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0; touch /parar/trocando; pedir_por_ssh 'publicar v1.1.0'; esperar_parada trocando", Cancellation);

        // Quando a conexão é cortada, e o sshd já percebeu
        await Server.ShellAsync("cortar_ssh; rm /parar/trocando", Cancellation);

        // Então a troca termina sozinha
        ScriptResult? situation = null;
        await BarPackage.WaitUntilAsync(
            async () => (situation = await Server.AskAsync("situacao", Cancellation)).Output.StartsWith("No ar: v1.1.0.", StringComparison.Ordinal),
            TimeSpan.FromSeconds(40),
            Cancellation);
        await shared.ShouldBeAsync(situation!, "situacao", 0, $"No ar: v1.1.0. Anterior: {First}.", Cancellation);
        await shared.ShouldBeOnAirAsync("v1.1.0", Cancellation);
    }

    // arquivos: no meio da troca dos arquivos. trocando: com a imagem nova no ar, sem ela responder. pronta: ela respondeu, e falta o
    // passo 8. entrada: no meio dele.
    [Theory(Timeout = TestTimeoutMilliseconds)]
    [InlineData("arquivos")]
    [InlineData("trocando")]
    [InlineData("pronta")]
    [InlineData("entrada")]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Falta_luz_no_meio_e_a_seguinte_nao_sobe_entao_volta_a_ultima_que_ficou_no_ar(string point)
    {
        // Dado uma publicação morta no meio, sem poder desfazer nada
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 'echo so-dela > so-dela; git rm -q preparar.sh'; versao v1.2.0; touch /chave/quebrada-v1.2.0", Cancellation);
        await PowerLossAsync(point, "publicar v1.1.0");
        var situation = await Server.AskAsync("situacao", Cancellation);
        if (point is not "arquivos" || !situation.Output.StartsWith($"No ar: {First}.", StringComparison.Ordinal))
        {
            await shared.ShouldBeAsync(situation, "situacao", 0, CutInTheMiddle, Cancellation);
        }

        // Quando a seguinte não sobe, então quem volta é a v1.0.0, com a imagem, os arquivos e o site dela
        await shared.ShouldAnswerAsync("publicar v1.2.0", 3, $"A versão v1.2.0 não ficou pronta. Continua no ar a {First}.", Cancellation);
        await shared.ShouldBeOnAirAsync(First, Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: {First}. Não há anterior.", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Falta_luz_no_meio_de_uma_ruim_e_ela_nunca_vira_a_anterior()
    {
        // Dado uma versão que não fica pronta, morta na espera
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 'echo ruim > ruim'; versao v1.2.0; touch /chave/quebrada-v1.1.0", Cancellation);
        await PowerLossAsync("trocando", "publicar v1.1.0");

        // Quando a boa entra, então a anterior é a v1.0.0, e a que nunca respondeu não volta de jeito nenhum
        await shared.ShouldAnswerAsync("publicar v1.1.0", 1, NotNewer, Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.2.0", 0, "Versão v1.2.0 no ar.", Cancellation);
        await shared.ShouldBeOnAirAsync("v1.2.0", Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: v1.2.0. Anterior: {First}.", Cancellation);
        await shared.ShouldAnswerAsync("voltar", 0, $"Versão {First} no ar.", Cancellation);
        await shared.ShouldBeOnAirAsync(First, Cancellation);
    }

    [Theory(Timeout = TestTimeoutMilliseconds)]
    [InlineData("trocando")]
    [InlineData("pronta")]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Falta_luz_no_meio_e_voltar_poe_a_que_estava_no_ar(string point)
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 'echo so-dela > so-dela; git rm -q preparar.sh'", Cancellation);
        await PowerLossAsync(point, "publicar v1.1.0");

        await shared.ShouldAnswerAsync("voltar", 0, $"Versão {First} no ar.", Cancellation);

        await shared.ShouldBeOnAirAsync(First, Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 1, NotNewer, Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Falta_luz_no_meio_da_volta_e_a_frase_diz_a_verdade_sobre_o_que_ficou_no_ar()
    {
        // Dado uma volta da v1.1.0 para a v1.0.0, morta na espera
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v1.1.0 'echo so-dela > so-dela; git rm -q preparar.sh'", Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);
        await PowerLossAsync("trocando", "voltar");
        await shared.ShouldAnswerAsync("situacao", 0, CutInTheMiddle, Cancellation);

        // Quando a pessoa pede de novo, então a versão da frase é a que está no ar, inteira
        var again = await Server.AskAsync("voltar", Cancellation);
        again.ExitCode.Should().Be(0, "a tela mostrou:\n{0}\nNo servidor:\n{1}", again.Screen, await shared.LogAsync(Cancellation));
        again.Output.TrimEnd().Should().BeOneOf($"Versão {First} no ar.", "Versão v1.1.0 no ar.");
        await shared.ShouldBeOnAirAsync(again.Output.Split(' ')[1], Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Outro_app_usa_o_mesmo_caminho_sem_tocar_no_Juker()
    {
        // Dado um segundo app preparado, com outro repositório e a mesma chave de quem assina
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var juker = await RunOfAsync("juker");
        var signer = await Server.ShellAsync("cut -d ' ' -f 1,2 /chaves/assina.pub", Cancellation);
        var prepared = await Server.RunAsync(
            "/srv/apps/juker/servidor/preparar-servidor.sh outro",
            Cancellation,
            PublisherAnswers.With($"{signer} publicar", PublisherAnswers.GitHub, "bar/outro"));
        prepared.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", prepared.Screen);
        try
        {
            await Server.ShellAsync("preparar_outro", Cancellation);

            // Quando a versão dele é publicada pela linha dele
            var published = await Server.AskAsync("publicar v3.0.0", Cancellation, "outro");

            // Então ele está no ar, e o Juker é o mesmo
            await shared.ShouldBeAsync(published, "publicar v3.0.0", 0, "Versão v3.0.0 no ar.", Cancellation);
            (await Server.ShellAsync("curl -sk --max-time 5 --resolve outro.internal:443:127.0.0.1 https://outro.internal/", Cancellation))
                .Should().Be("sou a v3.0.0");
            (await RunOfAsync("juker")).Should().Be(juker);
            await shared.ShouldAnswerAsync("situacao", 0, $"No ar: {First}. Não há anterior.", Cancellation);
        }
        finally
        {
            await Server.ShellAsync("tirar_outro", CancellationToken.None);
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-04")]
    public async Task Depois_da_primeira_publicacao_preparar_de_um_clone_e_recusado_e_o_de_dentro_roda()
    {
        // Dado um clone com um porteiro que não veio de uma versão assinada
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("echo '# de um clone' >> /codigo/deploy/servidor/porteiro.sh", Cancellation);
        try
        {
            var before = await Server.LinesAsync("retrato", Cancellation);

            var clone = await Server.RunAsync("/codigo/deploy/servidor/preparar-servidor.sh", Cancellation, PublisherAnswers.All);

            // Então ele diz qual usar, e nada mudou
            clone.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", clone.Screen);
            clone.Screen.Should().Contain("/srv/apps/juker/servidor/preparar-servidor.sh");
            (await Server.LinesAsync("retrato", Cancellation)).Should().Equal(before);

            // E o de dentro roda
            var inside = await Server.RunAsync("/srv/apps/juker/servidor/preparar-servidor.sh", Cancellation, PublisherAnswers.All);
            inside.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", inside.Screen);
            (await Server.ShellAsync("grep -c 'de um clone' /usr/local/bin/porteiro || true", Cancellation)).Should().Be("0");
        }
        finally
        {
            await Server.ShellAsync("sed -i '$d' /codigo/deploy/servidor/porteiro.sh", CancellationToken.None);
        }
    }

    // Faz o pedido e mata tudo o que ele tem rodando quando ele chega ao ponto.
    private async Task PowerLossAsync(string point, string request)
    {
        var watched = point switch
        {
            "arquivos" => "$pasta",
            "entrada" => "/srv/apps/entrada/sites/juker",
            "site" => "/srv/apps/entrada/sites/juker/site.caddy",
            _ => null,
        };
        await Server.ShellAsync(
            watched is null
            ? $"touch /parar/{point}; pedir_ao_lado '{request}'; esperar_parada {point}; queda"
            : $"queda_ao_mudar {watched} & esperar_parada olhando; pedir_ao_lado '{request}'; wait $!",
            Cancellation);
        (await Server.ShellAsync("pgrep 'publicar-app|atualizar' || true", Cancellation)).Should().BeEmpty("nada da publicação continua rodando");
    }

    // Uma linha do publicar-app, com a hora: a do Caddy não diz a quem lê o que isso muda.
    private async Task ShouldWarnAboutTheEdgeAsync() =>
        (await shared.LogAsync(Cancellation)).Should().MatchRegex(@"(?mi)^\d\d:\d\d:\d\d .*\bentrada\b");

    private async Task ShouldNotHaveDroppedTheOtherSiteAsync()
    {
        var answers = (await Server.ShellAsync("vigiar_fim", Cancellation)).Split(' ');
        int.Parse(answers[0], System.Globalization.CultureInfo.InvariantCulture).Should().BePositive("o outro site foi pedido o tempo todo");
        answers[1].Should().Be("0", "nenhum pedido ao outro site falhou");
    }

    private Task<string> RunOfAsync(string service, string project = "juker") =>
        Server.ShellAsync($"docker inspect --format '{{{{.Id}}}} {{{{.State.StartedAt}}}} {{{{.RestartCount}}}}' {project}-{service}-1", Cancellation);
}
