using System.Runtime.Versioning;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O que o <c>publicar-app</c> não põe no ar. Em toda recusa a frase é a da tabela, a saída é 1 e nada muda: nenhum contêiner reinicia,
/// e os arquivos, a entrada e o outro site ficam como estavam.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PublishServerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class RefusedVersionTests(SharedPublishServer shared)
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string First = SharedPublishServer.First;
    private const string Request = "publicar v1.1.0";

    private const string NotSigned = "Essa versão não tem a assinatura de quem publica.";
    private const string NotFound = "Essa versão não existe.";
    private const string NotPrepared = "Falta preparar o servidor. Nada mudou.";
    private const string BadFiles = "Os arquivos dessa versão têm um erro. Nada mudou.";
    private const string Busy = "Já há uma publicação ou uma cópia em andamento.";

    // O commit e a imagem de uma versão boa: falta só a etiqueta.
    private const string Good = "cd $trabalho; commit=\"$(mudar v1.1.0)\"; imagem=\"$(imagem v1.1.0)\"; ";

    // A mesma, com a etiqueta certa, para alguém estragar.
    private const string Signed = Good + "assinar v1.1.0 \"$commit\" \"$imagem\"; ";

    // O que a pessoa com a conta do GitHub, mas sem a senha de quem assina, consegue pôr no repositório. E os enganos de quem assina.
    private static readonly Dictionary<string, (string Arrange, string Sentence)> Cases = new(StringComparer.Ordinal)
    {
        ["número que não existe"] = ("true", NotFound),
        ["ramo com nome de versão"] = (Good + "git -C $github branch v1.1.0 main", NotFound),

        ["etiqueta sem assinatura"] =
            (Good + """git tag -a -F <(printf 'juker v1.1.0\n\nimagem: %s\n' "$imagem") v1.1.0 "$commit"; git push -q origin v1.1.0""", NotSigned),
        ["etiqueta leve"] = (Good + "git tag v1.1.0 \"$commit\"; git push -q origin v1.1.0", NotSigned),
        ["etiqueta leve num commit assinado"] = (
            Good + """
            printf 'juker v1.1.0\n\nimagem: %s\n' "$imagem" > /tmp/texto
            git -c gpg.format=ssh -c user.signingkey=/chaves/assina commit -q --allow-empty -S -F /tmp/texto
            git push -q origin HEAD:main; git tag v1.1.0; git push -q origin v1.1.0
            """,
            NotSigned),
        ["assinada com outra chave"] = (Good + "CHAVE=/chaves/outra assinar v1.1.0 \"$commit\" \"$imagem\"", NotSigned),
        ["assinada com a chave que o GitHub guarda"] = (Good + "CHAVE=/chaves/github assinar v1.1.0 \"$commit\" \"$imagem\"", NotSigned),
        ["imagem trocada depois da assinatura"] =
            (Signed + "outra=\"$(imagem v6.6.6)\"; git -C $github cat-file tag v1.1.0 | sed \"s|^imagem: .*|imagem: $outra|\" | etiqueta_crua v1.1.0", NotSigned),
        ["imagem acrescentada depois da assinatura"] =
            (Signed + "outra=\"$(imagem v6.6.6)\"; { git -C $github cat-file tag v1.1.0; echo \"imagem: $outra\"; } | etiqueta_crua v1.1.0", NotSigned),
        ["levada para outro commit"] =
            (Signed + "outro=\"$(mudar v6.6.6)\"; git -C $github cat-file tag v1.1.0 | sed \"s/^object .*/object $outro/\" | etiqueta_crua v1.1.0", NotSigned),
        ["antiga com nome novo"] = ($"git -C $github cat-file tag {First} | etiqueta_crua v1.1.0", NotSigned),
        ["antiga com nome novo também por dentro"] =
            ($"git -C $github cat-file tag {First} | sed 's/^tag .*/tag v1.1.0/' | etiqueta_crua v1.1.0", NotSigned),
        ["etiqueta sem assinatura em volta de uma assinada"] = (
            Signed + """
            printf 'juker v1.1.0\n\nimagem: %s\n' "$imagem" > /tmp/texto
            git tag -f -a -F /tmp/texto v1.1.0 "$(git rev-parse refs/tags/v1.1.0)" 2> /dev/null > /dev/null; git push -q -f origin refs/tags/v1.1.0
            """,
            NotSigned),
        ["assinatura feita para outra coisa"] = (
            Signed + """
            git -C $github cat-file tag v1.1.0 | sed '/^-----BEGIN SSH SIGNATURE-----$/,$d' > /tmp/texto
            rm -f /tmp/texto.sig; ssh-keygen -q -Y sign -n file -f /chaves/assina /tmp/texto 2> /dev/null
            cat /tmp/texto /tmp/texto.sig | etiqueta_crua v1.1.0
            """,
            NotSigned),

        ["assinada para outro app"] = (Good + "TITULO='outro v1.1.0' assinar v1.1.0 \"$commit\" \"$imagem\"", NotSigned),
        ["com a imagem de outro app"] = (Good + "assinar v1.1.0 \"$commit\" \"${imagem/\\/juker@/\\/outro@}\"", NotSigned),
        ["com uma imagem que só começa igual"] = (Good + "assinar v1.1.0 \"$commit\" \"${imagem/\\/juker@/\\/juker-outro@}\"", NotSigned),
        ["com a imagem de outro registro"] = (Good + "assinar v1.1.0 \"$commit\" \"registro.exemplo/${imagem#*/}\"", NotSigned),
        ["com a imagem pelo nome, e não pelo código"] = (Good + "assinar v1.1.0 \"$commit\" \"${imagem%@*}:v1.1.0\"", NotSigned),
        ["com o código da imagem cortado"] = (Good + "assinar v1.1.0 \"$commit\" \"${imagem%?}\"", NotSigned),
        ["sem imagem"] = (Good + "LINHA='sem imagem' assinar v1.1.0 \"$commit\" nenhuma", NotSigned),
        ["com duas imagens"] = (Good + "LINHA=\"imagem: $imagem\\nimagem: $imagem\" assinar v1.1.0 \"$commit\" nenhuma", NotSigned),

        ["fora da main"] = (
            """
            cd "$trabalho"; git checkout -q -b ramo; echo desvio > deploy/desvio; git add -A; git commit -q -m desvio; git push -q origin ramo
            assinar v1.1.0 "$(git rev-parse HEAD)" "$(imagem v1.1.0)"; git checkout -q main
            """,
            "Essa versão não está na main."),
        ["imagem que não existe no registro"] =
            (Good + "assinar v1.1.0 \"$commit\" \"${imagem%:*}:$(printf inexistente | sha256sum | cut -c1-64)\"",
                "Não consegui baixar a imagem dessa versão. Nada mudou."),

        ["compose.yaml torto"] = ("versao v1.1.0 'echo \"  torto: [\" >> compose.yaml'", BadFiles),
        ["compose.yaml que pede o que o .env não tem"] =
            ("versao v1.1.0 'sed -i \"s|^    read_only: true$|&\\n    hostname: \\\"\\${NAO_EXISTE:?falta}\\\"|\" compose.yaml; grep -q NAO_EXISTE compose.yaml'", BadFiles),
        // O zero no fim faz o Compose repetir o valor inteiro no erro, seja qual for a senha sorteada.
        ["compose.yaml com a senha do banco onde cabe um tamanho"] =
            ("versao v1.1.0 'sed -i \"s|^    read_only: true$|&\\n    shm_size: \\\"\\${JUKER_DB_PASSWORD}0\\\"|\" compose.yaml; grep -q shm_size compose.yaml'", BadFiles),
        ["site torto"] = ("versao v1.1.0 'echo diretiva_que_nao_existe >> site.caddy'", BadFiles),

        ["sem assinantes"] = (Signed + "rm /etc/apps/juker/assinantes", NotPrepared),
        ["sem app.conf"] = (Signed + "rm /etc/apps/juker/app.conf", NotPrepared),
        ["sem .env"] = (Signed + "rm $pasta/.env", NotPrepared),
        ["GitHub fora do ar"] = (Signed + "mv /github /fora", "Não consegui falar com o GitHub. Nada mudou."),
        ["cópia do banco que falha"] = (Signed + "rm -rf $pasta/copias; touch $pasta/copias", "A cópia do banco falhou. Nada mudou."),
        ["4 GB livres"] = (Signed + "echo 4096 > /falso/estado/disco-livre", "Menos de 5 GB livres. Nada mudou."),
    };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private PublishServer Server => shared.Server;

    public static TheoryData<string> CaseNames() => [.. Cases.Keys];

    [Theory(Timeout = TestTimeoutMilliseconds)]
    [MemberData(nameof(CaseNames))]
    [Trait("Spec", "SPEC-0060:IT-03")]
    public async Task Versao_recusada_tem_a_frase_dela_e_nada_muda(string name)
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var (arrange, sentence) = Cases[name];
        await Server.ShellAsync(arrange, Cancellation);

        await ShouldRefuseAsync(Request, sentence);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-03")]
    public async Task Versao_com_o_nome_do_projeto_de_outro_app_e_recusada_e_o_outro_continua()
    {
        // Dado outro app rodando, e uma versão assinada que usa o nome dele no compose.yaml
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync(
            "versao v1.1.0 'sed -i \"s/^name: juker$/name: outro/\" compose.yaml; grep -qx \"name: outro\" compose.yaml'; subir_vizinho", Cancellation);
        try
        {
            // Então ela não entra, e o retrato, que tem o contêiner do outro, é o mesmo
            (await Server.LinesAsync("retrato", Cancellation)).Should().ContainSingle(line => line.StartsWith("/outro-outro-1 ", StringComparison.Ordinal));
            await ShouldRefuseAsync(Request, BadFiles);
        }
        finally
        {
            await Server.ShellAsync("tirar_vizinho", CancellationToken.None);
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-03")]
    public async Task Versao_mais_antiga_que_a_do_ar_e_volta_sem_anterior_sao_recusadas()
    {
        // Dado uma assinada de verdade, na main, que nunca entrou e tem número menor
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync("versao v0.9.0", Cancellation);

        await ShouldRefuseAsync("publicar v0.9.0", "Essa versão não é mais nova que a última. Publique de novo, com outro número, ou use voltar.");
        await ShouldRefuseAsync("voltar", "Não há versão anterior.");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-03")]
    public async Task Depois_das_recusas_a_mesma_versao_assinada_direito_entra()
    {
        // Dado uma recusada pela assinatura, uma pelos arquivos e uma pelo espaço
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync(Good + "CHAVE=/chaves/outra assinar v1.1.0 \"$commit\" \"$imagem\"", Cancellation);
        await ShouldRefuseAsync(Request, NotSigned);
        await Server.ShellAsync("commit=\"$(mudar v1.1.0 'echo diretiva_que_nao_existe >> site.caddy')\"; assinar v1.1.0 \"$commit\" \"$(imagem v1.1.0)\"", Cancellation);
        await ShouldRefuseAsync(Request, BadFiles);
        await Server.ShellAsync(
            "commit=\"$(mudar v1.1.0 \"sed -i '/^diretiva_que_nao_existe$/d' site.caddy\")\"; assinar v1.1.0 \"$commit\" \"$(imagem v1.1.0)\"; echo 4096 > /falso/estado/disco-livre",
            Cancellation);
        await ShouldRefuseAsync(Request, "Menos de 5 GB livres. Nada mudou.");

        // Quando a causa some, então o número ainda vale: nenhuma delas chegou a trocar algo
        await Server.ShellAsync("echo 6144 > /falso/estado/disco-livre", Cancellation);
        await shared.ShouldAnswerAsync(Request, 0, "Versão v1.1.0 no ar.", Cancellation);
        await shared.ShouldBeOnAirAsync("v1.1.0", Cancellation);
        (await Server.LinesAsync("imagens", Cancellation)).Should().HaveCount(2, "as imagens das recusadas também saem");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-03")]
    public async Task Durante_uma_publicacao_as_outras_a_volta_e_a_copia_sao_recusadas()
    {
        // Dado uma publicação parada no meio
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync(
            "versao v1.1.0; versao v1.2.0; touch /parar/antes; pedir_ao_lado 'publicar v1.1.0'; esperar_parada antes", Cancellation);

        await ShouldRefuseAsync("publicar v1.2.0", Busy);
        await ShouldRefuseAsync("voltar", Busy);
        var backup = await Server.RunAsync("/srv/apps/juker/servidor/copia-diaria.sh", Cancellation);
        backup.ExitCode.Should().Be(1, "a cópia das 04:30 não roda por cima. Tela:\n{0}", backup.Screen);

        // Quando ela continua, então termina como se ninguém tivesse pedido nada
        await Server.ShellAsync("rm /parar/antes; ate 'a publicação terminar' grep -q '^saiu com' /tmp/ao-lado", Cancellation);
        (await Server.ShellAsync("cat /tmp/ao-lado", Cancellation)).Should().Be("Versão v1.1.0 no ar.\nsaiu com 0");
        await shared.ShouldBeOnAirAsync("v1.1.0", Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-03")]
    public async Task Durante_a_copia_da_madrugada_a_publicacao_e_recusada_e_depois_entra()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await Server.ShellAsync(
            "versao v1.1.0; touch /parar/copia; /srv/apps/juker/servidor/copia-diaria.sh > /tmp/copia 2>&1 < /dev/null & esperar_parada copia", Cancellation);

        await ShouldRefuseAsync(Request, Busy);

        await Server.ShellAsync("rm /parar/copia; ate 'a cópia terminar' grep -q 'Cópia pronta' /tmp/copia", Cancellation);
        await Server.ShellAsync("ate 'a trava da cópia sair' flock -n /srv/apps/juker true", Cancellation);
        await shared.ShouldAnswerAsync(Request, 0, "Versão v1.1.0 no ar.", Cancellation);
    }

    private async Task ShouldRefuseAsync(string request, string sentence)
    {
        var before = await Server.LinesAsync("retrato", Cancellation);
        await Server.ShellAsync("vigiar", Cancellation);

        await shared.ShouldAnswerAsync(request, 1, sentence, Cancellation);

        var answers = (await Server.ShellAsync("vigiar_fim", Cancellation)).Split(' ');
        answers[1].Should().Be("0", "nenhum pedido ao outro site falhou");
        (await Server.LinesAsync("retrato", Cancellation)).Should().Equal(before, "nada muda numa recusa");
        (await Server.RunAsync("test ! -e /srv/apps/juker/.env || /teste/publicacao vazou_no_registro", Cancellation)).Screen.Trim()
            .Should().BeEmpty("nenhum valor do .env vai para o registro");
    }
}
