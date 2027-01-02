using System.Runtime.Versioning;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Alerts;
using Juker.IntegrationTests.Package.Backblaze;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>A cópia da madrugada cifrada, enviada ao B2 e anunciada pelo sinal, com a chave que só grava.</summary>
[Trait("Category", "Integration")]
[Collection(PublishServerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class BackupSendingTests(SharedPublishServer shared)
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string Upload = FakeBackblaze.UploadOperation;
    private const string Authorize = FakeBackblaze.AuthorizeOperation;
    private const string GetUploadUrl = "b2_get_upload_url";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Copia_boa_chega_cifrada_com_o_nome_certo_so_a_chave_do_computador_abre_e_o_sinal_e_bom()
    {
        // Dado o envio ligado, e uma cópia que alguém fez à mão neste mesmo minuto: a desta vez ganha um número no nome
        await using var link = await BackupLink.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await link.Backup.ShellAsync(
            """
            for minuto in now '1 minute' '2 minutes'; do
              echo outra > "$pasta/copias/juker-$(TZ=America/Sao_Paulo date -d "$minuto" +%Y-%m-%d-%H%M).dump"
            done
            touch -d '1 hour ago' "$pasta"/copias/*
            """,
            Cancellation);
        var before = await link.Backup.WhatIsThereAsync(Cancellation);

        var result = await link.RunAsync(Cancellation);

        // Então um arquivo chega, e dele o computador tira a mesma cópia que ficou no servidor
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        var file = link.Arrived.Should().ContainSingle().Subject;
        var copy = (await link.Backup.CopiesAsync(Cancellation))[^1];
        copy.Should().EndWith("-2.dump", "é a desta vez");
        await link.ShouldOpenAsync(file, copy, Cancellation);

        // E o B2 só guarda bytes que não abre: nem com a chave pública e as do B2, que são tudo o que o servidor tem
        var bytes = Encoding.Latin1.GetString(file.Content);
        bytes.Should().StartWith("age-encryption.org/v1\n").And.NotContain("PGDMP").And.NotContainAny(NightlyBackup.FromTheBar);
        bytes[..bytes.IndexOf("\n--- ", StringComparison.Ordinal)].Split("\n-> ").Should().HaveCount(2, "só uma chave abre");
        (await link.Backup.Server.RunAsync(
            "sed -n 's/^COPIA_[A-Z0-9_]*=//p' /srv/apps/juker/.env > /tentativa; age --decrypt --identity /tentativa /arquivo.age > /aberta", Cancellation))
            .ExitCode.Should().NotBe(0);
        file.LockMode.Should().Be("compliance", "a trava é a do balde");

        // E a chave que só grava bastou: nada foi recusado, nem pedido além do envio
        link.B2.Refused.Should().BeEmpty();
        link.B2.Calls.Select(call => call.Operation).Should().BeEquivalentTo(Authorize, GetUploadUrl, Upload);

        // E o sinal é um só, bom, sem nada além do endereço dele
        var ping = link.Pings.Should().ContainSingle().Subject;
        ping.IsGood.Should().BeTrue();
        ping.Body.Should().BeEmpty();
        ShouldNotTellOnTheBar(ping);
        link.Signals.Pings.Should().HaveCount(1);
        link.Alerts.Calls.Should().BeEmpty();

        // E os programas que recebem segredo foram vistos pelo teste: se nenhum aparecesse, ele não provaria nada
        (await link.Backup.LinesAsync("grep -oE '\\[\"(age|curl)\"' /saida/programas | sort -u", Cancellation)).Should().Equal("[\"age\"", "[\"curl\"");

        // E nada da cifra fica no servidor
        (await link.Backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(before);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Cada_passo_que_falha_manda_um_sinal_so_com_o_nome_dele_e_depois_o_bom()
    {
        await using var link = await BackupLink.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await link.InstallAsync(Cancellation, total: 6, interval: 1, stalled: 2);
        var before = await link.Backup.WhatIsThereAsync(Cancellation);
        var publicKey = await link.Backup.ShellAsync("sed -n 's/^COPIA_CHAVE_PUBLICA=//p' \"$pasta/.env\" | tail -n 1", Cancellation);

        // Quando o Postgres está parado, então o passo é a cópia
        await link.Backup.ShellAsync("docker stop --time 5 juker-postgres-1 > /dev/null", Cancellation);
        await ShouldFailAtAsync("copia");
        await link.Backup.ShellAsync("docker start juker-postgres-1 > /dev/null; ate 'o banco voltar' banco_atende", Cancellation);

        // Quando a cópia não é a do banco no ar, é a prova
        await link.Backup.ShellAsync("copiar_outro_banco \"delete from venues.venues where slug = 'vazio'\"", Cancellation);
        await ShouldFailAtAsync("prova");
        await link.Backup.ShellAsync("consertar_copia", Cancellation);

        // Quando alguém cola no lugar da chave pública a que abre as cópias, é a cifra, e ela não aparece em lugar nenhum
        await link.Backup.SetAsync(Cancellation, ("COPIA_CHAVE_PUBLICA", link.SecretIdentity));
        await ShouldFailAtAsync("cifra");
        await link.Backup.SetAsync(Cancellation, ("COPIA_CHAVE_PUBLICA", publicKey));

        // Quando o B2 recusa todas as vezes, é o envio
        link.B2.Fail(Upload, 503, "service_unavailable");
        await ShouldFailAtAsync("envia");
        link.B2.Calls.Count(call => string.Equals(call.Operation, Upload, StringComparison.Ordinal)).Should().BeGreaterThan(1, "ele tenta de novo");

        // Quando ele não aceita a chave, também
        link.B2.Recover();
        link.B2.Fail(Authorize, 401, "unauthorized");
        await ShouldFailAtAsync("envia");

        // Quando tudo volta, então chega um sinal bom
        link.B2.Recover();
        await link.InstallAsync(Cancellation);
        var good = await link.RunAsync(Cancellation);
        good.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", good.Screen);
        link.Arrived.Should().ContainSingle();
        link.Pings.Should().ContainSingle().Which.IsGood.Should().BeTrue();
        link.Alerts.Calls.Should().BeEmpty("com o sinal ligado, o endereço de antes não recebe um segundo aviso");

        // Quando é o serviço de sinal que está fora, então a cópia é enviada do mesmo jeito, e o endereço dele não vai para a tela
        link.Signals.Status = 503;
        var silent = await link.RunAsync(Cancellation);
        silent.Screen.Should().NotContain("não existe", "fora do ar não é apagada");
        link.Arrived.Should().HaveCount(2);

        async Task ShouldFailAtAsync(string step)
        {
            var result = await link.RunAsync(Cancellation);
            result.ExitCode.Should().NotBe(0, "o passo {0} falhou. Tela:\n{1}", step, result.Screen);
            var ping = link.Pings.Should().ContainSingle("é um aviso só. Tela:\n{0}", result.Screen).Subject;
            ping.Kind.Should().Be("fail");
            ping.Body.Should().Be(step, "o sinal leva o nome do passo e mais nada");
            ShouldNotTellOnTheBar(ping);
            link.Arrived.Should().BeEmpty("nada é enviado");
            (await link.Backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(before);
            link.Signals.Forget();
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Com_a_verificacao_apagada_a_copia_vale_como_enviada_e_a_tela_diz_que_o_endereco_do_sinal_nao_existe()
    {
        // Dado alguém que apagou a verificação no site: o endereço dela continua respondendo 200, e ninguém mais é avisado de nada
        await using var link = await BackupLink.ReadyAsync(shared, TestContext.Current.CancellationToken);
        link.Signals.DeleteCheck(link.Check);

        // Quando a cópia dá certo, então ela foi enviada, e é o systemd que mostra a falha, com o motivo
        var sent = await link.RunAsync(Cancellation);
        await link.ShouldOpenAsync(link.Arrived.Should().ContainSingle().Subject, (await link.Backup.CopiesAsync(Cancellation))[^1], Cancellation);
        sent.Output.Should().Contain("Cópia enviada");
        ShouldSayTheAddressIsGone(sent);
        link.Signals.Lost.Should().ContainSingle("a cópia não falhou, e um segundo sinal diria que sim").Which.IsGood.Should().BeTrue();
        link.Alerts.Calls.Should().BeEmpty("a cópia chegou");

        // Quando um passo falha, então o motivo também aparece, e quem avisa, uma vez, é o endereço de antes
        link.Signals.Forget();
        await link.Backup.SetAsync(Cancellation, ("COPIA_CHAVE_PUBLICA", "age1-cortada"));
        var failed = await link.RunAsync(Cancellation);
        ShouldSayTheAddressIsGone(failed);
        link.Signals.Lost.Should().ContainSingle().Which.Body.Should().Be("cifra");
        link.Alerts.Texts.Should().ContainSingle().Which.Should().StartWith("A cópia de segurança do Juker falhou");
        link.Arrived.Should().ContainSingle();

        static void ShouldSayTheAddressIsGone(ScriptResult result)
        {
            result.Screen.Should().Contain("COPIA_SINAL_URL").And.Contain("não existe");
            result.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", result.Screen);
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Sem_endereco_de_sinal_o_envio_que_falha_avisa_uma_vez_pelo_endereco_de_antes()
    {
        // Dado o envio ligado sem COPIA_SINAL_URL, e um B2 que recebe a chamada e nunca responde
        await using var link = await BackupLink.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await link.Backup.SetAsync(Cancellation, ("COPIA_SINAL_URL", ""));
        await link.InstallAsync(Cancellation, total: 6, interval: 1, stalled: 2);
        link.B2.Hold(Upload);

        var started = TimeProvider.System.GetTimestamp();
        var result = await link.RunAsync(Cancellation);

        // Então ela desiste no prazo, e o aviso é um só
        result.ExitCode.Should().NotBe(0, "a tela mostrou:\n{0}", result.Screen);
        TimeProvider.System.GetElapsedTime(started).Should().BeLessThan(TimeSpan.FromMinutes(2), "o prazo vale também para uma chamada sem resposta");
        link.Alerts.Texts.Should().ContainSingle().Which.Should().StartWith("A cópia de segurança do Juker falhou");
        link.Signals.Pings.Should().BeEmpty();
        link.Arrived.Should().BeEmpty();

        // Quando o B2 volta, então ela envia, e ninguém é avisado
        link.B2.Recover();
        await link.InstallAsync(Cancellation);
        var good = await link.RunAsync(Cancellation);
        good.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", good.Screen);
        link.Arrived.Should().ContainSingle();
        link.Alerts.Calls.Should().HaveCount(1);

        // Quando o sinal está ligado e falta uma linha do envio, então ela diz qual, e o sinal não é bom: nada saiu do servidor
        await link.Backup.SetAsync(Cancellation, ("COPIA_SINAL_URL", link.Signals.AddressOf(link.Check)), ("COPIA_B2_BALDE", ""));
        var unlinked = await link.RunAsync(Cancellation);
        unlinked.Screen.Should().Contain("COPIA_B2_BALDE");
        link.Arrived.Should().HaveCount(1);
        link.Pings.Should().NotContain(ping => ping.IsGood);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task B2_recusando_calado_ou_cortando_a_conexao_ela_tenta_de_novo_ate_chegar_um_arquivo_inteiro()
    {
        await using var link = await BackupLink.ReadyAsync(shared, TestContext.Current.CancellationToken);

        // Dado um B2 que recusa uma vez cada chamada, de cada jeito que a documentação manda tentar de novo
        link.B2.Fail(Authorize, 503, "service_unavailable", times: 1);
        link.B2.Fail(GetUploadUrl, 401, "expired_auth_token", times: 1);
        link.B2.Fail(GetUploadUrl, 503, "service_unavailable", times: 1);
        link.B2.Fail(Upload, 503, "service_unavailable", times: 1);
        link.B2.Fail(Upload, 401, "expired_auth_token", times: 1);
        link.B2.Fail(Upload, 408, "request_timeout", times: 1);
        link.B2.Fail(Upload, 429, "too_many_requests", times: 1);

        // Quando a cópia roda, então chega na tentativa que sobra, com um sinal só, bom
        var refused = await link.RunAsync(Cancellation);
        refused.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", refused.Screen);
        link.B2.Refused.Should().HaveCount(7).And.NotContain(
            call => call.Code == "bad_auth_token", "o endereço de envio recusado não serve mais, e cada tentativa pede outro");
        await link.ShouldOpenAsync(link.Arrived.Should().ContainSingle().Subject, (await link.Backup.CopiesAsync(Cancellation))[^1], Cancellation);
        link.Pings.Should().ContainSingle().Which.IsGood.Should().BeTrue();

        // Dado um envio cortado no meio, outro em que só a resposta se perde, e um B2 que escreve o JSON de outro jeito
        link.Signals.Forget();
        link.B2.HasCompactJson = true;
        link.DoorToB2.CutNextUploads(HostDoor.Cut.InTheMiddle, HostDoor.Cut.BeforeTheAnswer);
        var cut = await link.RunAsync(Cancellation);
        cut.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", cut.Screen);

        // Então o que se repete no B2 é o mesmo arquivo, e o sinal é um só
        var copies = await link.Backup.CopiesAsync(Cancellation);
        var files = link.Arrived.Skip(1).ToList();
        files.Should().HaveCount(2, "da segunda vez o que se perdeu foi só a resposta");
        files[0].Content.Length.Should().BeGreaterThan(2 * HostDoor.SmallestUpload, "é maior que o pedaço que passa antes do corte");
        files.Select(file => file.Name).Distinct(StringComparer.Ordinal).Should().ContainSingle("a tentativa manda os mesmos bytes");
        await link.ShouldOpenAsync(files[1], copies[^1], Cancellation);
        link.Pings.Should().ContainSingle().Which.IsGood.Should().BeTrue();
        link.Alerts.Calls.Should().BeEmpty();
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Publicacao_no_meio_da_prova_e_do_envio_nao_e_recusada_nem_estraga_a_copia()
    {
        // Dado duas versões novas: uma troca o programa da cópia por outro que não funciona, e a outra o tira
        await using var link = await BackupLink.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await link.Backup.ShellAsync(
            """
            versao v1.1.0 'printf "#!/bin/bash\nexit 99\n" > servidor/copia-diaria.sh'
            versao v1.2.0 'git rm -q -f servidor/copia-diaria.sh'
            """,
            Cancellation);
        await link.InstallAsync(Cancellation, total: 600, interval: 0, stalled: 300);
        link.B2.Hold(Upload);

        // Quando uma entra com a cópia na prova, e o Juker novo muda o banco
        await link.Backup.StartAndStopAtProofAsync(Cancellation);
        var copy = (await link.Backup.CopiesAsync(Cancellation)).Should().ContainSingle().Subject;
        await shared.ShouldAnswerAsync("publicar v1.1.0", 0, "Versão v1.1.0 no ar.", Cancellation);
        await link.Backup.ShellAsync(
            """
            banco juker < /dev/null -c "delete from venues.venues where slug = 'vazio'" -c 'delete from venues.staff where user_name = $$gil3$$' \
              -c 'insert into queue."__EFMigrationsHistory" values ($$20990101000000_DaVersaoNova$$, $$10.0.0$$)'
            soltar_a_prova
            """,
            Cancellation);

        // E a outra, com ela no envio, e a conexão cai logo depois: a nova tentativa ainda precisa do arquivo
        await link.B2.ArrivedAsync(Upload, 1, Cancellation);
        await shared.ShouldAnswerAsync("publicar v1.2.0", 0, "Versão v1.2.0 no ar.", Cancellation);
        await link.DoorToB2.CutAllAsync();
        await link.B2.ArrivedAsync(Upload, 2, Cancellation);
        link.B2.Recover();

        // Então a cópia chega inteira, o sinal é bom, e a versão no ar continua a mesma
        (await link.Backup.FinishAsync(Cancellation)).Should().EndWith("saiu com 0");
        await link.ShouldOpenAsync(link.Arrived.Should().ContainSingle().Subject, copy, Cancellation);
        link.Pings.Should().ContainSingle().Which.IsGood.Should().BeTrue();
        link.Alerts.Calls.Should().BeEmpty();
        await shared.ShouldBeOnAirAsync("v1.2.0", Cancellation);
        (await link.Backup.WhatIsThereAsync(Cancellation)).Should().NotContain(line => line.Contains("juker-prova", StringComparison.Ordinal));
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Morta_no_meio_do_envio_ninguem_mais_le_o_que_sobrou_e_a_vez_seguinte_limpa_e_envia()
    {
        // Dado a cópia parada no envio
        await using var link = await BackupLink.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await link.InstallAsync(Cancellation, total: 600, stalled: 300);
        var before = await link.Backup.WhatIsThereAsync(Cancellation);
        await link.Backup.ShellAsync("touch /marca", Cancellation);
        link.B2.Hold(Upload);
        await link.Backup.ShellAsync("copiar_ao_lado", Cancellation);
        await link.B2.ArrivedAsync(Upload, 1, Cancellation);

        // Então a pasta está livre para os outros comandos, e nenhuma outra conta lê a cópia nem as chaves
        (await link.Backup.Server.RunAsync("flock -n /srv/apps/juker true", Cancellation)).ExitCode.Should().Be(0);
        (await link.Backup.LinesAsync(
            "for conta in ana publicador; do runuser -u $conta -- find /srv/apps /tmp /var/tmp /dev/shm /run /var/lib -xdev -type f -newer /marca -readable 2> /dev/null || true; done",
            Cancellation)).Should().BeEmpty();

        // Quando cai a luz
        await link.Backup.ShellAsync("queda", Cancellation);
        await link.ReopenDoorsAsync(Cancellation);
        link.B2.Recover();
        link.Arrived.Should().BeEmpty();
        link.Pings.Should().BeEmpty();

        // Então a vez seguinte funciona, e não sobra nada das duas
        var next = await link.RunAsync(Cancellation);
        next.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", next.Screen);
        await link.ShouldOpenAsync(link.Arrived.Should().ContainSingle().Subject, (await link.Backup.CopiesAsync(Cancellation))[^1], Cancellation);
        link.Pings.Should().ContainSingle().Which.IsGood.Should().BeTrue();
        (await link.Backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task No_servidor_de_verdade_ela_fala_com_o_B2_por_https_e_tenta_por_30_minutos()
    {
        // Os outros testes trocam estas constantes: aqui vale o que está no repositório
        await shared.OnAirAsync(TestContext.Current.CancellationToken);

        (await shared.Server.LinesAsync(
            "sed -nE 's/^(readonly )?((B2|ESPERA|INTERVALO|SEM_RESPOSTA)=)/\\2/p' /original/servidor/copia-diaria.sh | tr -d \"\\\"'\"", Cancellation))
            .Should().BeEquivalentTo("B2=https://api.backblazeb2.com", "ESPERA=1800", "INTERVALO=60", "SEM_RESPOSTA=60");
    }

    private static void ShouldNotTellOnTheBar(SignalPing ping) =>
        ping.Everything.Should().NotContainAny([.. NightlyBackup.FromTheBar, "juker.internal", PackageFolder.Contact, BackupLink.BucketName, ".dump"]);
}
