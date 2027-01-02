using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Alerts;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// A cópia da madrugada provada num banco descartável antes de valer, ainda sem o envio ligado: o aviso sai pelo endereço da SPEC-0006.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PublishServerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class BackupProofTests(SharedPublishServer shared)
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string BackupFailed = "A cópia de segurança do Juker falhou.";

    private static readonly string[] SendVariables = ["COPIA_CHAVE_PUBLICA", "COPIA_B2_BALDE", "COPIA_B2_CHAVE_ID", "COPIA_B2_CHAVE"];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Sem_o_envio_ligado_ela_copia_prova_num_banco_sem_rede_diz_o_que_falta_e_nao_deixa_nada()
    {
        // Dado um servidor com um bar e sem nenhuma linha do envio
        await using var inbox = await AlertInbox.StartAsync();
        var backup = await NightlyBackup.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await using var door = await backup.Server.OpenDoorAsync(inbox.Address, Cancellation);
        await backup.SetAsync(Cancellation, ("JUKER_ALERTS_URL", inbox.Address.AbsoluteUri));
        var before = await backup.WhatIsThereAsync(Cancellation);

        // Quando a cópia chega à prova
        await backup.StartAndStopAtProofAsync(Cancellation);

        // Então o banco descartável é o Postgres do pacote, sem rede, com 512 MB, fora do Compose e sem nada do banco de verdade
        var proof = await backup.LinesAsync(
            """
            docker inspect juker-prova --format '{{.HostConfig.NetworkMode}}
            {{.HostConfig.Memory}}
            {{index .Config.Labels "com.docker.compose.project"}}.'
            [[ "$(docker inspect --format '{{.Image}}' juker-prova)" == "$(docker inspect --format '{{.Image}}' juker-postgres-1)" ]] && echo 'mesma imagem'
            """,
            Cancellation);
        proof.Should().Equal("none", "536870912", ".", "mesma imagem");
        (await backup.LinesAsync("docker inspect --format '{{range .Mounts}}{{println .Name .Source}}{{end}}' juker-prova", Cancellation))
            .Should().NotContain(mount => mount.Contains("juker_", StringComparison.Ordinal), "os volumes do Juker ficam fora da prova");
        (await backup.ShellAsync("docker inspect juker-prova", Cancellation)).Should().NotContain(shared.DatabasePassword);

        // E a trava da pasta já está livre, para uma publicação não ser recusada
        (await backup.Server.RunAsync("flock -n /srv/apps/juker true", Cancellation)).ExitCode.Should().Be(0);

        // Quando ela continua, então termina bem, com uma cópia, diz o que falta para enviar, e ninguém é avisado
        await backup.ShellAsync("soltar_a_prova", Cancellation);
        var screen = await backup.FinishAsync(Cancellation);
        screen.Should().EndWith("saiu com 0").And.ContainAll(SendVariables);
        (await backup.CopiesAsync(Cancellation)).Should().ContainSingle();
        inbox.Calls.Should().BeEmpty();
        inbox.ShouldNotAppearIn(screen);

        // E do banco descartável não sobra nada, nem os dados
        (await backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(before);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Com_so_parte_das_linhas_ela_diz_quais_faltam_e_nao_mostra_as_que_ha()
    {
        // Dado o .env com duas das quatro linhas do envio, e uma delas vazia
        const string Secret = "chave-inventada-do-b2";
        var backup = await NightlyBackup.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await backup.SetAsync(Cancellation, ("COPIA_B2_BALDE", "balde-inventado"), ("COPIA_B2_CHAVE", Secret), ("COPIA_B2_CHAVE_ID", ""));

        var result = await backup.RunAsync(Cancellation);

        // Então ela copia, cita as duas que faltam e não mostra o valor de nenhuma
        result.Screen.Should().Contain("COPIA_CHAVE_PUBLICA").And.Contain("COPIA_B2_CHAVE_ID").And.NotContain("COPIA_B2_BALDE");
        result.Screen.Should().NotMatchRegex(@"COPIA_B2_CHAVE\b", "essa está preenchida").And.NotContain(Secret);
        (await backup.CopiesAsync(Cancellation)).Should().ContainSingle();
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Copia_que_nao_abre_ou_nao_e_a_do_banco_no_ar_falha_com_um_aviso_so()
    {
        await using var inbox = await AlertInbox.StartAsync();
        var backup = await NightlyBackup.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await using var door = await backup.Server.OpenDoorAsync(inbox.Address, Cancellation);
        await backup.SetAsync(Cancellation, ("JUKER_ALERTS_URL", inbox.Address.AbsoluteUri));
        var before = await backup.WhatIsThereAsync(Cancellation);

        // Dado, de cada vez, uma cópia que o copia.sh dá por boa
        (string What, string Command)[] cases =
        [
            ("o disco estragou o arquivo depois de conferido", "estragar_copia"),
            ("falta um bar", "copiar_outro_banco \"delete from venues.venues where slug = 'vazio'\""),
            ("falta uma pessoa da equipe", "copiar_outro_banco \"delete from venues.staff where user_name = 'gil3'\""),
            ("falta a última migration", "copiar_outro_banco 'delete from venues.\"__EFMigrationsHistory\" where \"MigrationId\" = (select max(\"MigrationId\") from venues.\"__EFMigrationsHistory\")'"),
            ("são tantas migrations quantas no ar, mas uma é outra", "copiar_outro_banco 'update queue.\"__EFMigrationsHistory\" set \"MigrationId\" = $$20200101000000_Outra$$ where \"MigrationId\" = (select max(\"MigrationId\") from queue.\"__EFMigrationsHistory\")'"),
            ("o banco tem uma tabela que o Postgres copia e não restaura", "consertar_copia; tabela_que_nao_restaura"),
        ];
        var alerts = 0;
        foreach (var (what, command) in cases)
        {
            await backup.ShellAsync(command, Cancellation);

            // Quando a cópia roda, então ela falha, com um aviso só
            var result = await backup.RunAsync(Cancellation);
            result.Output.Should().Contain("Cópia pronta", "{0}, e quem descobre é a prova", what);
            result.ExitCode.Should().NotBe(0, "{0}. Tela:\n{1}", what, result.Screen);
            inbox.Texts.Should().HaveCount(++alerts, "{0}. Tela:\n{1}", what, result.Screen).And.OnlyContain(text => text == BackupFailed);
            inbox.ShouldNotAppearIn(result.Screen);

            // E nada sobra
            (await backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(before, what);
        }

        // Quando a causa some, então a próxima dá certo
        await backup.ShellAsync("banco juker -c 'drop table public.nao_restaura' < /dev/null", Cancellation);
        var good = await backup.RunAsync(Cancellation);
        good.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", good.Screen);
        inbox.Calls.Should().HaveCount(alerts);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Morta_no_meio_da_prova_a_vez_seguinte_limpa_o_que_sobrou_e_funciona()
    {
        // Dado a luz que cai com o banco descartável no ar
        var backup = await NightlyBackup.ReadyAsync(shared, TestContext.Current.CancellationToken);
        var before = await backup.WhatIsThereAsync(Cancellation);
        await backup.StartAndStopAtProofAsync(Cancellation);
        await backup.ShellAsync("queda", Cancellation);
        (await backup.WhatIsThereAsync(Cancellation)).Should().Contain("contêiner juker-prova", "é o que a queda deixa");

        // Quando chega a vez seguinte, então ela funciona, e não sobra nada das duas
        var next = await backup.RunAsync(Cancellation);
        next.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", next.Screen);
        (await backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(before);
    }
    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Com_o_servidor_acabando_de_ligar_ela_espera_o_Postgres_e_copia()
    {
        // Dado a hora perdida com o servidor desligado: a cópia começa com o contêiner do banco no ar e o Postgres dele ainda não
        var backup = await NightlyBackup.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await backup.ShellAsync("ligar_banco_devagar; copiar_ao_lado; esperar_conferencias", Cancellation);
        (await backup.ShellAsync("cat /saida/tela", Cancellation)).Should().BeEmpty("ela ainda espera");
        (await backup.CopiesAsync(Cancellation)).Should().BeEmpty();

        // Quando o Postgres atende, então a cópia é feita e provada
        await backup.ShellAsync("soltar_o_banco", Cancellation);
        (await backup.FinishAsync(Cancellation)).Should().EndWith("saiu com 0");
        (await backup.CopiesAsync(Cancellation)).Should().ContainSingle();
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Com_uma_copia_na_prova_a_segunda_recusa_sem_avisar_ninguem_nem_estragar_a_primeira()
    {
        // Dado a cópia da madrugada parada na prova
        await using var inbox = await AlertInbox.StartAsync();
        var backup = await NightlyBackup.ReadyAsync(shared, TestContext.Current.CancellationToken);
        await using var door = await backup.Server.OpenDoorAsync(inbox.Address, Cancellation);
        await backup.SetAsync(Cancellation, ("JUKER_ALERTS_URL", inbox.Address.AbsoluteUri));
        var before = await backup.WhatIsThereAsync(Cancellation);
        await backup.StartAndStopAtProofAsync(Cancellation);
        var during = await backup.WhatIsThereAsync(Cancellation);
        const string Proof = "docker inspect --format '{{.Id}} {{.State.Running}}' juker-prova";
        var proof = await backup.ShellAsync(Proof, Cancellation);

        // Quando alguém a roda à mão, então a segunda diz o motivo e sai, sem aviso, sem outra cópia e sem tocar no banco da prova
        var second = await backup.RunAsync(Cancellation);
        second.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", second.Screen);
        second.Screen.Should().Contain("Outra cópia diária está em andamento.");
        inbox.Calls.Should().BeEmpty("a primeira ainda pode dar certo");
        (await backup.CopiesAsync(Cancellation)).Should().ContainSingle();
        (await backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(during);
        (await backup.ShellAsync(Proof, Cancellation)).Should().Be(proof);

        // E a primeira termina bem
        await backup.ShellAsync("soltar_a_prova", Cancellation);
        (await backup.FinishAsync(Cancellation)).Should().EndWith("saiu com 0");
        inbox.Calls.Should().BeEmpty();
        (await backup.WhatIsThereAsync(Cancellation)).Should().BeEquivalentTo(before);
    }
}
