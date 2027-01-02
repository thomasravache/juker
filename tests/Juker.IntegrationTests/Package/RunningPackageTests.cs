using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.IntegrationTests.Harness;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O pacote de verdade no ar: primeira subida, queda, cópia, restauração e atualização.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class RunningPackageTests(SharedPackage shared) : IClassFixture<SharedPackage>
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string BackupFailed = "A cópia falhou. As cópias antigas continuam em copias/.";
    private const string NotABackup = "Esse arquivo não é uma cópia inteira do Juker.";

    // Vem antes do pg_dump de verdade no PATH do contêiner do Postgres.
    private const string CuttingPgDump = """
        #!/bin/bash
        inteira="$(mktemp)"
        /usr/lib/postgresql/18/bin/pg_dump "$@" > "$inteira"
        head -c "$(($(stat -c %s "$inteira") / 2))" "$inteira"
        rm "$inteira"

        """;

    private const UnixFileMode OnlyOwnerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OnlyOwnerFolder = OnlyOwnerFile | UnixFileMode.UserExecute;

    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-03")]
    public async Task Primeira_subida_abre_a_pagina_inicial_em_https_com_estilo_e_compressao()
    {
        // Dado o pacote subido por preparar.sh e atualizar.sh sem argumento
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var built = BuiltImage().Match(shared.Installation!.Output);
        built.Success.Should().BeTrue("a tela mostrou:\n{0}", shared.Installation.Output);
        shared.Installation.Output.Should().Contain($"O Juker está no ar em {package.PublicUrl} com a imagem {built.Value}.");
        var builtAt = DateTime.ParseExact(built.Groups["quando"].Value, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        builtAt.Should().BeOnOrAfter(LocalTime(shared.InstallationStart).AddSeconds(-1))
            .And.BeOnOrBefore(LocalTime(shared.InstallationEnd), "a etiqueta é a hora de São Paulo");

        // Quando a página inicial é aberta em HTTPS
        using var client = package.CreateClient();
        using var home = await GetAsync(client, "/", "gzip");

        // Então ela vem inteira, comprimida e sabendo que é HTTPS
        home.StatusCode.Should().Be(HttpStatusCode.OK);
        home.Content.Headers.ContentEncoding.Should().Equal("gzip");
        BarPackage.HeaderOf(home, "Strict-Transport-Security").Should().NotBeEmpty("o Juker reconhece o HTTPS do Caddy");
        var html = await UnzipAsync(home);
        html.Should().Contain("Uma música de cada comanda por rodada. Ninguém paga para passar na frente.");
        using var modern = await GetAsync(client, "/", "zstd");
        modern.Content.Headers.ContentEncoding.Should().Equal("zstd");

        // E a folha de estilo que ela cita tem conteúdo
        var stylesheet = Stylesheet().Match(html);
        stylesheet.Success.Should().BeTrue("a página cita uma folha de estilo:\n{0}", html);
        using var css = await GetAsync(client, stylesheet.Groups["href"].Value, encoding: null);
        css.StatusCode.Should().Be(HttpStatusCode.OK);
        css.Content.Headers.ContentType?.MediaType.Should().Be("text/css");
        (await css.Content.ReadAsStringAsync(Cancellation)).Should().NotBeNullOrWhiteSpace();

        // E a porta sem HTTPS só leva para o site
        using var plain = package.CreatePlainClient();
        using var redirect = await GetAsync(plain, "/", encoding: null);
        ((int)redirect.StatusCode).Should().BeInRange(300, 399);
        redirect.Headers.Location.Should().Be(new Uri("https://juker.internal/"));

        // E um endereço que não existe mostra a página de erro do Juker
        using var missing = await GetAsync(client, "/nao-existe", encoding: null);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        WebUtility.HtmlDecode(await missing.Content.ReadAsStringAsync(Cancellation)).Should().Contain("Página não encontrada.");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-03")]
    public async Task Conteiner_do_Juker_roda_em_Production_sem_root_sem_rotas_de_teste_e_sem_porta_publicada()
    {
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // Por dentro da rede do pacote, o Juker responde se está pronto e não tem as rotas de teste
        var ready = await package.Folder.ComposeAsync(FromCaddy("/health/ready"), Cancellation);
        ready.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", ready.Screen);
        var testRoute = await package.Folder.ComposeAsync(FromCaddy("/_test/ping"), Cancellation);
        testRoute.ExitCode.Should().NotBe(0);
        testRoute.Error.Should().Contain("404");

        // E o contêiner é de Production, com o contato digitado e sem root
        (await InJukerAsync(package, "printenv", "ASPNETCORE_ENVIRONMENT")).Should().Be("Production");
        (await InJukerAsync(package, "printenv", "Juker__Contact")).Should().Be(PackageFolder.Contact);
        (await InJukerAsync(package, "id", "-u")).Should().NotBe("0");

        // E quem vem de fora só alcança o Caddy
        (await package.InspectAsync("juker", "{{len .HostConfig.PortBindings}}", Cancellation)).Should().Be("0");
        (await package.InspectAsync("postgres", "{{len .HostConfig.PortBindings}}", Cancellation)).Should().Be("0");
        (await package.InspectAsync("caddy", "{{len .HostConfig.PortBindings}}", Cancellation)).Should().Be("2");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-05")]
    public async Task Juker_que_cai_volta_sozinho_e_os_dados_ficam_depois_de_desligar_e_ligar()
    {
        // Dado uma linha gravada no banco
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await package.SqlAsync("create table prova_05 (texto text); insert into prova_05 values ('fica')", Cancellation);
        var before = await package.RunOfAsync("juker", Cancellation);
        var started = TimeProvider.System.GetTimestamp();

        // Quando o processo do Juker é encerrado por dentro. O comando pode cair junto com o contêiner: o resultado dele não importa
        await package.Folder.ComposeAsync(["exec", "-T", "juker", "bash", "-c", "kill -TERM 1"], Cancellation);

        // Então o contêiner reinicia sozinho e o site volta em até 60 s
        var limit = TimeSpan.FromSeconds(60);
        var restarted = await BarPackage.WaitUntilAsync(
            async () => await package.RunOfAsync("juker", Cancellation) is var now
                && !string.Equals(now, before, StringComparison.Ordinal)
                && now.EndsWith(" true", StringComparison.Ordinal),
            limit,
            Cancellation);
        restarted.Should().BeTrue("o contêiner do Juker volta sozinho");
        var left = limit - TimeProvider.System.GetElapsedTime(started);
        (await package.HomeStatusAsync(Cancellation, left)).Should().Be(HttpStatusCode.OK, "o site volta em até 60 s");

        // E, depois de desligar e ligar o pacote, a linha continua lá
        await package.ComposeAsync(Cancellation, "down");
        await package.ComposeAsync(Cancellation, "up", "--detach");
        (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
        (await package.SqlAsync("select texto from prova_05", Cancellation)).Should().Equal("fica");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-06")]
    public async Task Copia_nova_nao_troca_a_do_mesmo_minuto_e_so_a_mais_antiga_sai()
    {
        // Dado doze cópias de 1 a 12 dias atrás, duas com o nome do minuto e do seguinte, e um arquivo de outra pessoa
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await package.SqlAsync("create table prova_06 (texto text); insert into prova_06 values ('copiada')", Cancellation);
        var folder = package.Folder.Backups;
        File.SetUnixFileMode(folder, OnlyOwnerFolder | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        var old = AddOldBackups(folder, days: 12);
        var now = TimeProvider.System.GetUtcNow();
        string[] sameMinute = [BackupName(now), BackupName(now.AddMinutes(1))];
        foreach (var name in sameMinute)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, name), name, Cancellation);
        }

        await File.WriteAllTextAsync(Path.Combine(folder, "lista.txt"), "lista", Cancellation);
        File.SetLastWriteTimeUtc(Path.Combine(folder, "lista.txt"), now.AddDays(-30).UtcDateTime);

        // Quando o copia.sh roda
        var result = await package.Folder.RunAsync("copia.sh", [], Cancellation);
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);

        // Então nasce uma cópia com outro final, e só a de 12 dias atrás sai
        string[] kept = [.. old[..^1], .. sameMinute, "lista.txt"];
        var created = Names(folder).Except(kept, StringComparer.Ordinal).Should().ContainSingle().Subject;
        created.Should().BeOneOf(sameMinute.Select(name => name.Replace(".dump", "-2.dump", StringComparison.Ordinal)));
        Names(folder).Should().BeEquivalentTo([.. kept, created]);
        result.Output.Should().Contain($"Cópia pronta: copias/{created}");
        foreach (var name in kept[..^1])
        {
            (await File.ReadAllTextAsync(Path.Combine(folder, name), Cancellation)).Should().Be(name, "o que já estava lá não muda");
        }

        (await File.ReadAllTextAsync(Path.Combine(folder, "lista.txt"), Cancellation)).Should().Be("lista");

        // E ela é uma cópia de verdade, que só o dono lê
        var list = await ListAsync(package, await File.ReadAllBytesAsync(Path.Combine(folder, created), Cancellation));
        list.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", list.Screen);
        list.Output.Should().Contain("TABLE DATA public prova_06");
        File.GetUnixFileMode(folder).Should().Be(OnlyOwnerFolder);
        File.GetUnixFileMode(Path.Combine(folder, created)).Should().Be(OnlyOwnerFile);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-06")]
    public async Task Copia_nova_fica_mesmo_com_as_antigas_datadas_no_futuro()
    {
        // Dado 14 cópias feitas com o relógio adiantado
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var folder = package.Folder.Backups;
        var old = AddOldBackups(folder, days: 14);
        var now = TimeProvider.System.GetUtcNow();
        for (var i = 0; i < old.Length; i++)
        {
            File.SetLastWriteTimeUtc(Path.Combine(folder, old[i]), now.AddDays(old.Length - i).UtcDateTime);
        }

        // Quando o copia.sh roda, então a nova fica, e a que sai é a mais antiga das outras
        var result = await package.Folder.RunAsync("copia.sh", [], Cancellation);
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        var created = Names(folder).Except(old, StringComparer.Ordinal).Should().ContainSingle("a cópia de agora nunca é a que sai").Subject;
        Names(folder).Should().BeEquivalentTo([.. old[..^1], created]);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-07")]
    public async Task Copia_que_sai_cortada_nao_ganha_o_nome_final()
    {
        // Dado um pg_dump que perde o fim da cópia e mesmo assim diz que deu certo, com o índice dela inteiro
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await package.SqlAsync(
            "create table prova_07 as select md5(random()::text) as texto from generate_series(1, 50000)", Cancellation);
        await BackupAsync(package);
        var before = await SnapshotAsync(package.Folder.Backups);
        var install = await package.Folder.ComposeAsync(
            ["exec", "-T", "postgres", "bash", "-c", "cat > /usr/local/bin/pg_dump && chmod 755 /usr/local/bin/pg_dump"],
            Cancellation,
            Encoding.UTF8.GetBytes(CuttingPgDump));
        install.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", install.Screen);
        try
        {
            var cut = await package.Folder.ComposeAsync(
                ["exec", "-T", "postgres", "bash", "-c", "pg_dump -U juker -Fc juker | pg_restore --list"], Cancellation);
            cut.ExitCode.Should().Be(0, "o corte precisa passar no pg_restore --list, que lê só o começo: {0}", cut.Error);

            // Quando o copia.sh roda
            var result = await package.Folder.RunAsync("copia.sh", [], Cancellation);

            // Então ele percebe, e a pasta fica igual
            result.Error.Should().Contain(BackupFailed);
            result.ExitCode.Should().Be(1);
            (await SnapshotAsync(package.Folder.Backups)).Should().Equal(before);
        }
        finally
        {
            await package.ComposeAsync(CancellationToken.None, "exec", "-T", "postgres", "rm", "/usr/local/bin/pg_dump");
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-07")]
    public async Task Copia_que_falha_nao_deixa_arquivo_incompleto_nem_mexe_nas_antigas()
    {
        // Dado uma cópia boa
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await BackupAsync(package);
        var before = await SnapshotAsync(package.Folder.Backups);

        // Quando o Postgres está parado
        await package.ComposeAsync(Cancellation, "stop", "postgres");
        var failed = await package.Folder.RunAsync("copia.sh", [], Cancellation);

        // Então a cópia falha e a pasta fica igual
        failed.Error.Should().Contain(BackupFailed);
        failed.ExitCode.Should().Be(1);
        (await SnapshotAsync(package.Folder.Backups)).Should().Equal(before);

        // E, com ele de volta, funciona
        await package.ComposeAsync(Cancellation, "up", "--detach", "--wait", "postgres");
        await BackupAsync(package);
        (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-08")]
    public async Task Restaurar_volta_aos_dados_da_copia_e_a_copia_de_antes_desfaz()
    {
        // Dado a linha "antes" na cópia mais antiga de 14, e depois dela outra linha, outra tabela e as sobras de uma restauração
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var folder = package.Folder;
        await package.SqlAsync("create table prova_08 (texto text); insert into prova_08 values ('antes')", Cancellation);
        var backup = await BackupAsync(package);
        File.SetLastWriteTimeUtc(Path.Combine(folder.Backups, backup), TimeProvider.System.GetUtcNow().AddDays(-20).UtcDateTime);
        AddOldBackups(folder.Backups, days: 13);
        var before = Names(folder.Backups);
        await package.SqlAsync("insert into prova_08 values ('depois'); create table prova_08_nova (texto text)", Cancellation);
        await package.SqlAsync("create database juker_nova", Cancellation);
        await package.SqlAsync("create database juker_antiga", Cancellation);

        // Quando ela é restaurada por caminho relativo, de outra pasta, num terminal que tem outra imagem em JUKER_IMAGE
        var exported = await package.TagAsync(package.Image!, Cancellation);
        var restore = await folder.RunAsync(
            "restaurar.sh",
            [$"../deploy/copias/{backup}"],
            Cancellation,
            answers: "RESTAURAR\n",
            from: folder.Elsewhere,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_IMAGE"] = exported });

        // Então o script diz o que fez, como desfazer e que as senhas voltaram
        restore.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", restore.Screen);
        var undo = Names(folder.Backups).Except(before, StringComparer.Ordinal).Should().ContainSingle("há uma cópia de antes").Subject;
        restore.Output.Should().Contain($"Os dados de {backup} estão no ar. Para desfazer: ./restaurar.sh copias/{undo}\n");
        restore.Output.Split('\n').Should().Contain(
            "As senhas da equipe voltaram a ser as daquele dia. Quem saiu ou trocou a senha depois disso precisa de uma nova: "
            + "docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue <bar> --user <usuário>");

        // E só os dados da cópia existem, sem sobra no banco nem cópia apagada
        (await package.SqlAsync("select texto from prova_08", Cancellation)).Should().Equal("antes");
        (await package.SqlAsync("select to_regclass('prova_08_nova') is null", Cancellation)).Should().Equal("t");
        (await DatabasesAsync(package)).Should().Equal("juker", "postgres");
        Names(folder.Backups).Should().BeEquivalentTo([.. before, undo], "a limpeza não conta nem apaga o arquivo pedido");
        (await ImageOnAirAsync(package)).Should().Be(package.Image, "restaurar os dados não troca a imagem do .env pela do terminal");
        (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);

        // Quando a cópia de antes é restaurada, então tudo volta
        var undone = await folder.RunAsync(
            "restaurar.sh", [$"copias/{undo}"], Cancellation, answers: "RESTAURAR\n", from: folder.Deploy);
        undone.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", undone.Screen);
        (await package.SqlAsync("select texto from prova_08 order by texto", Cancellation)).Should().Equal("antes", "depois");
        (await package.SqlAsync("select to_regclass('prova_08_nova') is null", Cancellation)).Should().Equal("f");
        (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-09")]
    public async Task Restaurar_recusa_sem_mudar_nada_nem_reiniciar_o_Juker()
    {
        // Dado o pacote no ar e uma cópia grande o bastante para o índice dela caber na primeira metade
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var folder = package.Folder;
        await package.SqlAsync(
            "create table prova_09 as select md5(random()::text) as texto from generate_series(1, 50000)", Cancellation);
        var good = Path.Combine(folder.Elsewhere, "boa.dump");
        File.Move(Path.Combine(folder.Backups, await BackupAsync(package)), good, overwrite: true);
        var whole = await File.ReadAllBytesAsync(good, Cancellation);
        var half = whole[..(whole.Length / 2)];
        (await ListAsync(package, half)).ExitCode.Should().Be(0, "o corte precisa passar no pg_restore --list, que lê só o começo");
        await File.WriteAllBytesAsync(Path.Combine(folder.Elsewhere, "cortada.dump"), half, Cancellation);
        await File.WriteAllTextAsync(Path.Combine(folder.Elsewhere, "texto.dump"), "isto não é uma cópia", Cancellation);
        await package.SqlAsync("insert into prova_09 values ('de agora')", Cancellation);
        var run = await package.RunOfAsync("juker", Cancellation);

        // Então cada caso sai com 1 e o texto dele
        await ShouldRefuseRestoreAsync(package, [], "", "Uso: ./restaurar.sh copias/juker-AAAA-MM-DD-HHMM.dump");
        await ShouldRefuseRestoreAsync(package, ["nao-existe.dump"], "RESTAURAR\n", NotABackup);
        await ShouldRefuseRestoreAsync(package, ["texto.dump"], "RESTAURAR\n", NotABackup);
        await ShouldRefuseRestoreAsync(package, ["cortada.dump"], "RESTAURAR\n", NotABackup);

        await package.ComposeAsync(Cancellation, "stop", "postgres");
        await ShouldRefuseRestoreAsync(package, ["boa.dump"], "sim\n", "Nada foi mudado.");

        Directory.Delete(folder.Backups, recursive: true);
        await File.WriteAllTextAsync(folder.Backups, "não é uma pasta", Cancellation);
        await ShouldRefuseRestoreAsync(package, ["boa.dump"], "RESTAURAR\n", "A cópia de antes falhou. Nada foi mudado.");

        // E nada mudou
        (await package.RunOfAsync("juker", Cancellation)).Should().Be(run, "nenhuma recusa para o Juker");
        (await package.SqlAsync("select count(*) from prova_09 where texto = 'de agora'", Cancellation)).Should().Equal("1");
        (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-09")]
    public async Task Restauracao_que_falha_no_meio_deixa_os_dados_de_antes_no_ar()
    {
        // Dado a cópia de uma tabela que não entra em banco de outro nome
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await package.SqlAsync(
            "create table prova_09_presa (texto text, check (current_database() = 'juker')); insert into prova_09_presa values ('antes')",
            Cancellation);
        try
        {
            var backup = await BackupAsync(package);
            await package.SqlAsync("insert into prova_09_presa values ('depois')", Cancellation);

            // Quando ela é restaurada
            var result = await package.Folder.RunAsync(
                "restaurar.sh", [Path.Combine(package.Folder.Backups, backup)], Cancellation, answers: "RESTAURAR\n");

            // Então o script avisa, e os dados de agora continuam no ar
            result.Error.Should().Contain("A restauração falhou. Os dados de antes continuam valendo.");
            result.ExitCode.Should().Be(1);
            (await package.SqlAsync("select texto from prova_09_presa order by texto", Cancellation)).Should().Equal("antes", "depois");
            (await DatabasesAsync(package)).Should().Equal("juker", "postgres");
            (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            // Com ela no banco, nenhuma outra cópia desta classe poderia ser restaurada.
            await package.SqlAsync("drop table prova_09_presa", CancellationToken.None);
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-09")]
    public async Task Restauracao_interrompida_no_meio_deixa_os_dados_de_antes_no_ar()
    {
        // Dado a cópia de uma tabela que demora um minuto para entrar em banco de outro nome
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await package.SqlAsync(
            "create table prova_09_lenta (texto text, check (current_database() = 'juker' or pg_sleep(60)::text = '')); "
            + "insert into prova_09_lenta values ('antes')",
            Cancellation);
        try
        {
            var backup = await BackupAsync(package);
            await package.SqlAsync("insert into prova_09_lenta values ('depois')", Cancellation);

            // Quando o script é encerrado com a tabela entrando no banco novo
            var halfway = false;
            var result = await package.Folder.RunAsync(
                "restaurar.sh",
                [Path.Combine(package.Folder.Backups, backup)],
                Cancellation,
                answers: "RESTAURAR\n",
                whileRunning: async script =>
                {
                    halfway = await BarPackage.WaitUntilAsync(
                        () => IsRestoringAsync(package), TimeSpan.FromSeconds(60), Cancellation);
                    await ChildProcess.SignalGroupAsync("TERM", script, Cancellation);
                });

            // Então ele desfaz o que começou, e os dados de agora continuam no ar
            halfway.Should().BeTrue("o sinal precisa chegar no meio da restauração. Tela:\n{0}", result.Screen);
            result.Error.Should().Contain("A restauração falhou. Os dados de antes continuam valendo.");
            result.ExitCode.Should().NotBe(0);
            (await package.SqlAsync("select texto from prova_09_lenta order by texto", Cancellation)).Should().Equal("antes", "depois");
            (await DatabasesAsync(package)).Should().Equal("juker", "postgres");
            (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            // Com ela no banco, toda restauração desta classe levaria um minuto a mais.
            await package.SqlAsync("drop table prova_09_lenta", CancellationToken.None);
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-10")]
    public async Task Atualizar_copia_antes_troca_a_imagem_e_faz_valer_o_Caddyfile_novo()
    {
        // Dado a mesma imagem com outra etiqueta e um Caddyfile novo
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await package.SqlAsync("create table prova_10 (texto text); insert into prova_10 values ('fica')", Cancellation);
        var tag = await package.TagAsync(package.Image!, Cancellation);
        var env = EnvExceptImage(package);
        var caddyfile = await File.ReadAllTextAsync(shared.CaddyfilePath, Cancellation);
        SiteBlock().Count(caddyfile).Should().Be(1, "o Caddyfile tem um site, com o nome do .env");
        var changed = SiteBlock().Replace(caddyfile, "$0\n\theader X-Prova 1");
        await shared.ReplaceCaddyfileAsync(Encoding.UTF8.GetBytes(changed), Cancellation);

        // Quando o atualizar.sh recebe a etiqueta, num terminal que ainda tem a imagem de antes em JUKER_IMAGE
        var result = await package.Folder.RunAsync(
            "atualizar.sh",
            [tag],
            Cancellation,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_IMAGE"] = package.Image! });

        // Então ela está no ar e no .env, que não muda em mais nada
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        result.Output.Should().Contain($"O Juker está no ar em {package.PublicUrl} com a imagem {tag}.");
        (await ImageOnAirAsync(package)).Should().Be(tag);
        package.Image.Should().Be(tag);
        EnvExceptImage(package).Should().Equal(env);
        File.GetUnixFileMode(package.Folder.EnvFile).Should().Be(OnlyOwnerFile);

        // E houve uma cópia antes, os dados ficaram e o Caddyfile novo vale
        Names(package.Folder.Backups).Should().ContainSingle().Which.Should().MatchRegex(BackupFile());
        (await package.SqlAsync("select texto from prova_10", Cancellation)).Should().Equal("fica");
        using var client = package.CreateClient();
        using var home = await GetAsync(client, "/", encoding: null);
        home.StatusCode.Should().Be(HttpStatusCode.OK);
        BarPackage.HeaderOf(home, "X-Prova").Should().Be("1", "o Caddyfile novo precisa valer");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-11")]
    public async Task Imagem_que_nunca_fica_pronta_volta_sozinha_para_a_anterior()
    {
        // Dado uma imagem que sobe, mas nunca responde na porta 8080
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var previous = package.Image;
        var bad = await package.TagAsync(await package.CaddyImageAsync(Cancellation), Cancellation);

        // Quando o atualizar.sh a recebe
        var result = await package.Folder.RunAsync(
            "atualizar.sh",
            [bad],
            Cancellation,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_WAIT_SECONDS"] = "40" });

        // Então ele mostra o log dela, avisa e volta para a anterior
        result.Error.Should().Contain($"A imagem {bad} não ficou pronta em 40 s. O Juker voltou para {previous}.");
        result.ExitCode.Should().Be(3, "a anterior voltou");
        result.Screen.Should().Contain("serving initial configuration", "é o log da imagem que não ficou pronta");
        (await ImageOnAirAsync(package)).Should().Be(previous);
        package.Image.Should().Be(previous);
        (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-12")]
    public async Task Atualizar_recusa_sem_mexer_no_env_nem_no_que_esta_no_ar()
    {
        // Dado o pacote no ar
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var folder = package.Folder;
        var env = await File.ReadAllBytesAsync(folder.EnvFile, Cancellation);
        var run = await package.RunOfAsync("juker", Cancellation);
        var sameImage = await package.TagAsync(package.Image!, Cancellation);

        // Então cada caso sai com 1 e o texto dele
        await ShouldRefuseUpdateAsync(folder, ["juker:nao-existe"], "A imagem juker:nao-existe não está nesta máquina.");
        await ShouldRefuseUpdateAsync(
            folder, [], "Não achei o código do Juker. Informe uma imagem pronta: ./atualizar.sh juker:AAAAMMDD-HHMMSS");
        await ShouldRefuseUpdateAsync(
            folder, [], "A imagem não foi montada. Nada foi atualizado.", await BrokenRepositoryAsync(folder));

        Directory.Delete(folder.Backups, recursive: true);
        await File.WriteAllTextAsync(folder.Backups, "não é uma pasta", Cancellation);
        await ShouldRefuseUpdateAsync(folder, [sameImage], "A cópia falhou. Nada foi atualizado.");

        // E nada mudou
        (await File.ReadAllBytesAsync(folder.EnvFile, Cancellation)).Should().Equal(env);
        (await package.RunOfAsync("juker", Cancellation)).Should().Be(run);
        (await package.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0035:IT-12")]
    public async Task Espera_que_nao_e_numero_de_segundos_e_recusada_antes_de_mudar_algo()
    {
        // Dado o pacote no ar, uma cópia boa e outra etiqueta da mesma imagem
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var folder = package.Folder;
        var backup = Path.Combine(folder.Backups, await BackupAsync(package));
        var tag = await package.TagAsync(package.Image!, Cancellation);
        var env = await File.ReadAllBytesAsync(folder.EnvFile, Cancellation);
        var backups = await SnapshotAsync(folder.Backups);
        var run = await package.RunOfAsync("juker", Cancellation);

        // Quando JUKER_WAIT_SECONDS não serve, então os dois scripts dizem o nome dela e saem com 1
        (string Script, string Argument)[] calls = [("atualizar.sh", tag), ("restaurar.sh", backup)];
        foreach (var (script, argument) in calls)
        {
            foreach (var wait in (string[])["noventa", "0", "1.5"])
            {
                var result = await folder.RunAsync(
                    script,
                    [argument],
                    Cancellation,
                    answers: "RESTAURAR\n",
                    environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_WAIT_SECONDS"] = wait });
                result.Error.Should().Contain("JUKER_WAIT_SECONDS", "o {0} não aceita {1}", script, wait);
                result.ExitCode.Should().Be(1);
            }
        }

        // E nada mudou, nem uma cópia a mais
        (await File.ReadAllBytesAsync(folder.EnvFile, Cancellation)).Should().Equal(env);
        (await SnapshotAsync(folder.Backups)).Should().Equal(backups);
        (await package.RunOfAsync("juker", Cancellation)).Should().Be(run);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-12")]
    public async Task Sem_o_env_os_tres_scripts_pedem_o_preparar()
    {
        using var folder = new PackageFolder();
        await File.WriteAllTextAsync(Path.Combine(folder.Elsewhere, "copia.dump"), "qualquer", Cancellation);

        (string Script, string[] Arguments)[] calls = [("atualizar.sh", []), ("copia.sh", []), ("restaurar.sh", ["copia.dump"])];
        foreach (var (script, arguments) in calls)
        {
            var result = await folder.RunAsync(script, arguments, Cancellation);

            result.Error.Should().Contain("Falta o .env. Rode ./preparar.sh primeiro.", "é o que falta para o {0}", script);
            result.ExitCode.Should().Be(1);
            File.Exists(folder.EnvFile).Should().BeFalse();
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0058:IT-01")]
    public async Task Cento_e_cinquenta_acessos_juntos_esperam_o_banco_travado_e_a_copia_entra_logo_depois()
    {
        // Dado o pacote no ar, com a tabela dos bares travada por 4 segundos
        const int Visits = 150;
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        using var client = package.CreateClient();
        var address = $"/b/nao-existe-{PackageFolder.RandomLetters()}";
        var locking = package.SqlAsync(
            "BEGIN; LOCK TABLE venues.venues IN ACCESS EXCLUSIVE MODE; SELECT pg_sleep(4); COMMIT;", CancellationToken.None);
        try
        {
            var locked = await BarPackage.WaitUntilAsync(
                () => IsVenuesLockedAsync(package), TimeSpan.FromSeconds(30), Cancellation, every: TimeSpan.FromMilliseconds(100));
            locked.Should().BeTrue("a trava precisa valer antes de os acessos chegarem");

            // Quando 150 acessos chegam no mesmo instante a um bar que não existe, e o copia.sh roda logo depois
            var statuses = await Task.WhenAll(Enumerable.Range(0, Visits).Select(async _ =>
            {
                using var response = await GetAsync(client, address, encoding: null);
                return response.StatusCode;
            }));
            var backup = await package.Folder.RunAsync("copia.sh", [], Cancellation);

            // Então os 150 recebem 404, nenhum recebe 500, e a cópia está na pasta
            using var both = new AssertionScope();
            statuses.CountBy(status => (int)status).Should().BeEquivalentTo([KeyValuePair.Create(404, Visits)]);
            backup.ExitCode.Should().Be(0, "a cópia precisa entrar no banco. Tela:\n{0}", backup.Screen);
            Names(package.Folder.Backups).Should().ContainSingle().Which.Should().MatchRegex(BackupFile());
        }
        finally
        {
            // O pacote é de toda a classe: a trava acaba aqui, dê certo ou não.
            await locking;
        }
    }

    private static async Task ShouldRefuseRestoreAsync(BarPackage package, string[] arguments, string answers, string message)
    {
        var result = await package.Folder.RunAsync("restaurar.sh", arguments, Cancellation, answers);
        result.Error.Should().Contain(message);
        result.ExitCode.Should().Be(1, "é a recusa de [{0}]", string.Join(' ', arguments));
    }

    private static async Task ShouldRefuseUpdateAsync(PackageFolder folder, string[] arguments, string message, string? repository = null)
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal);
        if (repository is not null)
        {
            environment["JUKER_REPO"] = repository;
        }

        var result = await folder.RunAsync("atualizar.sh", arguments, Cancellation, environment: environment);
        result.Error.Should().Contain(message);
        result.ExitCode.Should().Be(1, "é a recusa de [{0}]", string.Join(' ', arguments));
    }

    // Um projeto que não compila e que não procura nada na internet.
    private static async Task<string> BrokenRepositoryAsync(PackageFolder folder)
    {
        var repository = Path.Combine(folder.Elsewhere, "codigo-quebrado");
        var host = Directory.CreateDirectory(Path.Combine(repository, "src", "Juker.Host")).FullName;
        await File.WriteAllTextAsync(
            Path.Combine(repository, "nuget.config"),
            "<configuration><packageSources><clear /></packageSources></configuration>",
            Cancellation);
        await File.WriteAllTextAsync(
            Path.Combine(host, "Juker.Host.csproj"),
            """<Project Sdk="Microsoft.NET.Sdk.Web"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""",
            Cancellation);
        await File.WriteAllTextAsync(Path.Combine(host, "Program.cs"), "isto não compila", Cancellation);
        return repository;
    }

    // Roda o copia.sh e devolve o nome do arquivo que nasceu.
    private static async Task<string> BackupAsync(BarPackage package)
    {
        var before = Names(package.Folder.Backups);
        var result = await package.Folder.RunAsync("copia.sh", [], Cancellation);
        result.ExitCode.Should().Be(0, "a cópia precisa sair. Tela:\n{0}", result.Screen);
        return Names(package.Folder.Backups).Except(before, StringComparer.Ordinal).Should().ContainSingle().Subject;
    }

    // Arquivos juker-*.dump de 1 a N dias atrás, do mais novo ao mais antigo. O conteúdo é o próprio nome.
    private static string[] AddOldBackups(string folder, int days)
    {
        var now = TimeProvider.System.GetUtcNow();
        var names = new List<string>();
        for (var day = 1; day <= days; day++)
        {
            var name = BackupName(now.AddDays(-day));
            var path = Path.Combine(folder, name);
            File.WriteAllText(path, name);
            File.SetLastWriteTimeUtc(path, now.AddDays(-day).UtcDateTime);
            names.Add(name);
        }

        return [.. names];
    }

    private static string BackupName(DateTimeOffset instant) =>
        string.Create(CultureInfo.InvariantCulture, $"juker-{LocalTime(instant):yyyy-MM-dd-HHmm}.dump");

    private static DateTime LocalTime(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, SaoPaulo).DateTime;

    private static string[] Names(string folder) => [.. new DirectoryInfo(folder).EnumerateFileSystemInfos().Select(entry => entry.Name)];

    // Nome, data e conteúdo de cada arquivo da pasta.
    private static async Task<string[]> SnapshotAsync(string folder)
    {
        var entries = new List<string>();
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles().OrderBy(file => file.Name, StringComparer.Ordinal))
        {
            var content = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(file.FullName, Cancellation)));
            entries.Add(string.Create(CultureInfo.InvariantCulture, $"{file.Name} {file.LastWriteTimeUtc:O} {content}"));
        }

        return [.. entries];
    }

    private static Task<ScriptResult> ListAsync(BarPackage package, byte[] backup) =>
        package.Folder.ComposeAsync(["exec", "-T", "postgres", "pg_restore", "--list"], Cancellation, backup);

    private static Task<string[]> DatabasesAsync(BarPackage package) =>
        package.SqlAsync("select datname from pg_database where not datistemplate order by datname", Cancellation);

    // A tabela lenta está entrando no banco novo neste momento.
    private static async Task<bool> IsRestoringAsync(BarPackage package) => await package.SqlAsync(
        "select 1 from pg_stat_activity where datname = 'juker_nova' and wait_event = 'PgSleep'", Cancellation) is ["1"];

    private static async Task<bool> IsVenuesLockedAsync(BarPackage package) => await package.SqlAsync(
        "select 1 from pg_locks where relation = 'venues.venues'::regclass and mode = 'AccessExclusiveLock' and granted",
        Cancellation) is ["1"];

    private static Task<string> ImageOnAirAsync(BarPackage package) => package.InspectAsync("juker", "{{.Config.Image}}", Cancellation);

    private static string[] EnvExceptImage(BarPackage package) =>
        [.. File.ReadAllLines(package.Folder.EnvFile).Where(line => !line.StartsWith("JUKER_IMAGE=", StringComparison.Ordinal))];

    private static string[] FromCaddy(string path) =>
        ["exec", "-T", "caddy", "wget", "-q", "-T", "5", "-O", "/dev/null", $"http://juker:8080{path}"];

    private static async Task<string> InJukerAsync(BarPackage package, params string[] command) =>
        (await package.Folder.ComposeAsync(["exec", "-T", "juker", .. command], Cancellation)).Output.TrimEnd('\n');

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? encoding)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.RelativeOrAbsolute));
        if (encoding is not null)
        {
            request.Headers.Add("Accept-Encoding", encoding);
        }

        return await client.SendAsync(request, Cancellation);
    }

    private static async Task<string> UnzipAsync(HttpResponseMessage response)
    {
        await using var body = await response.Content.ReadAsStreamAsync(Cancellation);
        await using var gzip = new GZipStream(body, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return WebUtility.HtmlDecode(await reader.ReadToEndAsync(Cancellation));
    }

    [GeneratedRegex(@"\bjuker:(?<quando>\d{8}-\d{6})\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BuiltImage();

    [GeneratedRegex(@"^juker-\d{4}-\d{2}-\d{2}-\d{4}\.dump$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BackupFile();

    [GeneratedRegex(@"<link[^>]*rel=""stylesheet""[^>]*href=""(?<href>[^""]+)""|<link[^>]*href=""(?<href>[^""]+)""[^>]*rel=""stylesheet""", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Stylesheet();

    // A linha que abre o site: {$JUKER_DOMAIN} {
    [GeneratedRegex(@"^\{\$JUKER_DOMAIN[^}\n]*\}[^{\n]*\{[ \t]*$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SiteBlock();
}
