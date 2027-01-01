using System.Globalization;
using System.Net;
using System.Runtime.Versioning;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Alerts;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O pacote no servidor: publicar, copiar todo dia, refazer o servidor com a cópia baixada e registrar os acessos.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class ServerPackageTests(SharedPackage shared) : IClassFixture<SharedPackage>
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string Domain = "juker.internal";
    private const string DailyBackup = "servidor/copia-diaria.sh";
    private const string BackupFailed = "A cópia de segurança do Juker falhou.";
    private const string AccessLog = "/registros/juker/acesso.log";
    private const string ForgedAddress = "203.0.113.9";

    private const UnixFileMode OnlyOwnerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    // Uma cópia que falha leva 1 ou 2 s, e o aviso espera no máximo 10 s.
    private static readonly TimeSpan FailureLimit = TimeSpan.FromSeconds(15);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0006:IT-02")]
    public async Task Publica_no_servidor_e_a_copia_baixada_refaz_o_bar_em_outro()
    {
        // Dado a imagem já testada nesta máquina e um servidor só com os arquivos do pacote e o .env do preparar.sh
        var machine = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        await machine.ComposeAsync(Cancellation, "stop");
        await using var bar = await PreparedAsync();
        using var server = new FakeServer(bar.Folder);
        var env = EnvExceptImage(bar);

        // Quando ela é publicada
        var publish = await server.RunAsync(machine.Folder, "publicar.sh", [FakeServer.Destination], Cancellation, "PUBLICAR\n");

        // Então o site abre em HTTPS pelo nome, e do .env do servidor só a imagem mudou
        publish.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", publish.Screen);
        publish.Screen.Should().Contain(
            $"O Juker está no ar em {bar.PublicUrl} com a imagem {machine.Image}.", "o que o atualizar.sh do servidor diz aparece aqui");
        server.Destinations.Should().NotBeEmpty().And.OnlyContain(destination => destination == FakeServer.Destination);
        server.DockerCalls.Should().Contain(call => call.StartsWith("load", StringComparison.Ordinal), "a imagem vai por SSH");
        (await bar.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
        bar.Image.Should().Be(machine.Image);
        EnvExceptImage(bar).Should().Equal(env);
        File.GetUnixFileMode(bar.Folder.EnvFile).Should().Be(OnlyOwnerFile);

        // Dado uma linha gravada lá, na cópia do dia, que é trazida para ~/juker-copias
        await bar.SqlAsync("create table prova_0006 (texto text); insert into prova_0006 values ('fica')", Cancellation);
        var daily = await bar.Folder.RunAsync(DailyBackup, [], Cancellation);
        daily.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", daily.Screen);
        var download = await server.RunAsync(machine.Folder, "baixar-copia.sh", [FakeServer.Destination], Cancellation);
        download.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", download.Screen);
        var copy = Directory.GetFiles(Path.Combine(server.MachineHome, "juker-copias")).Should().ContainSingle().Subject;
        download.Output.Should().Contain($"Cópia guardada em {copy}");

        // Quando o servidor se perde e um pacote novo, com outra senha, recebe essa cópia
        await bar.ComposeAsync(Cancellation, "stop");
        await using var rebuilt = await PreparedAsync();
        rebuilt.Folder.Variable("JUKER_DB_PASSWORD").Should().NotBe(bar.Folder.Variable("JUKER_DB_PASSWORD"));
        var install = await rebuilt.Folder.RunAsync("atualizar.sh", [machine.Image!], Cancellation);
        install.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", install.Screen);
        var restore = await rebuilt.Folder.RunAsync("restaurar.sh", [copy], Cancellation, answers: "RESTAURAR\n");

        // Então a linha está lá, e o site abre
        restore.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", restore.Screen);
        (await rebuilt.SqlAsync("select texto from prova_0006", Cancellation)).Should().Equal("fica");
        (await rebuilt.HomeStatusAsync(Cancellation)).Should().Be(HttpStatusCode.OK);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0006:IT-03")]
    public async Task Copia_diaria_so_avisa_quando_falha_e_nunca_mostra_o_endereco()
    {
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var env = await File.ReadAllBytesAsync(package.Folder.EnvFile, Cancellation);
        try
        {
            // Dado um destino dos avisos, com um caminho secreto
            var inbox = await AlertInbox.StartAsync();
            await using (inbox)
            {
                package.Folder.SetVariable("JUKER_ALERTS_URL", inbox.Address.AbsoluteUri);

                // Quando a cópia dá certo, então há uma a mais, e ninguém é avisado
                var (copied, _) = await RunDailyAsync(package);
                copied.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", copied.Screen);
                Backups(package).Should().ContainSingle();
                inbox.Calls.Should().BeEmpty();
                inbox.ShouldNotAppearIn(copied.Screen);

                // Quando o Postgres está parado, então ela falha e manda um aviso só
                await package.ComposeAsync(Cancellation, "stop", "postgres");
                var (failed, _) = await RunDailyAsync(package);
                failed.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", failed.Screen);
                inbox.Texts.Should().Equal(BackupFailed);
                var call = inbox.Calls[0];
                call.Method.Should().Be("POST");
                call.Path.Should().Be(inbox.Address.AbsolutePath);
                call.ContentType.Should().StartWith("application/json");
                inbox.ShouldNotAppearIn(failed.Screen);

                // Quando o destino recebe o aviso e não responde, então a cópia desiste dele
                inbox.IsHolding = true;
                var (held, heldFor) = await RunDailyAsync(package);
                held.ExitCode.Should().Be(1);
                heldFor.Should().BeLessThan(FailureLimit);
                inbox.Texts.Should().Equal(BackupFailed, BackupFailed);
                inbox.ShouldNotAppearIn(held.Screen);
                inbox.IsHolding = false;

                // Quando não há endereço no .env, então ela só falha
                package.Folder.SetVariable("JUKER_ALERTS_URL", "");
                var (silent, silentFor) = await RunDailyAsync(package);
                silent.ExitCode.Should().Be(1);
                silentFor.Should().BeLessThan(FailureLimit);
                inbox.Calls.Should().HaveCount(2, "sem endereço ninguém é avisado");
            }

            // Quando o destino está desligado, também
            package.Folder.SetVariable("JUKER_ALERTS_URL", inbox.Address.AbsoluteUri);
            var (unreachable, unreachableFor) = await RunDailyAsync(package);
            unreachable.ExitCode.Should().Be(1);
            unreachableFor.Should().BeLessThan(FailureLimit);
            inbox.ShouldNotAppearIn(unreachable.Screen);
            Backups(package).Should().ContainSingle("as falhas não mexem na cópia que deu certo");
        }
        finally
        {
            await File.WriteAllBytesAsync(package.Folder.EnvFile, env, CancellationToken.None);
        }
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0006:IT-05")]
    public async Task Registro_de_acesso_guarda_so_a_hora_o_endereco_e_a_porta()
    {
        // Dado o pacote no ar, com os acessos que já estavam no registro
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);
        var before = await AccessesAsync(package);
        var start = TimeProvider.System.GetUtcNow();
        var cookie = Guid.NewGuid().ToString("N");

        // Quando duas páginas são abertas, uma com a comanda no endereço, por alguém que forja de onde vem
        using var client = package.CreateClient();
        foreach (var path in (string[])["/", "/b/rock?comanda=12"])
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
            request.Headers.Add("Cookie", $"prova={cookie}");
            request.Headers.Add("X-Forwarded-For", ForgedAddress);
            using var response = await client.SendAsync(request, Cancellation);
        }

        // Então o registro ganha duas linhas
        string[] lines = [];
        await BarPackage.WaitUntilAsync(
            async () => (lines = await AccessesAsync(package)).Length >= before.Length + 2, TimeSpan.FromSeconds(10), Cancellation);
        lines.Should().HaveCount(before.Length + 2, "é uma linha por acesso em {0}", AccessLog);

        // E cada uma só tem a hora em UTC, o endereço e a porta da conexão, além do que o Caddy escreve sempre igual
        var added = lines[before.Length..];
        var addresses = new List<string>();
        foreach (var line in added)
        {
            using var access = JsonDocument.Parse(line);
            Fields(access.RootElement).Should().BeEquivalentTo("level", "ts", "logger", "msg", "request");
            access.RootElement.GetProperty("msg").GetString().Should().Be("handled request");
            var written = access.RootElement.GetProperty("ts").GetString()!;
            written.Should().EndWith("Z", "a hora é em UTC");
            DateTimeOffset.Parse(written, CultureInfo.InvariantCulture)
                .Should().BeOnOrAfter(start.AddSeconds(-1)).And.BeOnOrBefore(TimeProvider.System.GetUtcNow().AddSeconds(1));
            line.Should().Contain($"\"ts\":\"{written[..14]}", "é o que a linha C do roteiro procura");

            var connection = access.RootElement.GetProperty("request");
            Fields(connection).Should().BeEquivalentTo("remote_ip", "remote_port");
            var address = connection.GetProperty("remote_ip").GetString()!;
            IPAddress.TryParse(address, out _).Should().BeTrue("'{0}' é o endereço da conexão", address);
            address.Should().NotBe(ForgedAddress);
            addresses.Add(address);
            int.Parse(connection.GetProperty("remote_port").GetString()!, CultureInfo.InvariantCulture).Should().BeInRange(1, 65_535);
        }

        string.Join('\n', lines).Should().NotContainAny("comanda", "rock", cookie, ForgedAddress);

        // E o que sai no log do contêiner continua sem o endereço
        var log = await package.ComposeAsync(Cancellation, "logs", "--no-log-prefix", "caddy");
        addresses.Should().OnlyContain(address => !EdgeTests.Mentions(log, address), "o log do Caddy não diz quem era o cliente:\n{0}", log);
        log.Should().NotContain("handled request");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0006:IT-05")]
    public async Task Registro_de_acesso_e_guardado_por_184_dias_em_pedacos_de_5_MB()
    {
        var package = await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // Dado o Caddyfile como o Caddy do contêiner o entende
        var adapted = await package.ComposeAsync(
            Cancellation, "exec", "-T", "caddy", "caddy", "adapt", "--config", "/etc/caddy/Caddyfile");
        using var config = JsonDocument.Parse(adapted);

        // Então o registro de acesso tem os dois limites escritos: sem eles, o Caddy guardaria 10 pedaços por 90 dias
        var writers = config.RootElement.GetProperty("logging").GetProperty("logs").EnumerateObject()
            .Where(log => log.Value.TryGetProperty("writer", out var writer)
                && writer.TryGetProperty("filename", out var file)
                && string.Equals(file.GetString(), AccessLog, StringComparison.Ordinal))
            .Select(log => log.Value.GetProperty("writer"))
            .ToList();
        var rotation = writers.Should().ContainSingle("o registro de acesso fica em {0}", AccessLog).Subject;
        rotation.GetProperty("roll_size_mb").GetInt32().Should().Be(5);
        rotation.GetProperty("roll_keep").GetInt32().Should().Be(10_000);
        rotation.GetProperty("roll_keep_days").GetInt32().Should().Be(184);

        // E os pedaços são comprimidos, o padrão do Caddy
        (!rotation.TryGetProperty("roll_gzip", out var gzip) || gzip.GetBoolean()).Should().BeTrue();
    }

    private static async Task<BarPackage> PreparedAsync()
    {
        var package = new BarPackage(Domain);
        try
        {
            var preparation = await package.PrepareAsync(Cancellation);
            preparation.ExitCode.Should().Be(0, "o preparar.sh precisa criar o .env. Tela:\n{0}", preparation.Screen);
            return package;
        }
        catch
        {
            await package.DisposeAsync();
            throw;
        }
    }

    private static async Task<(ScriptResult Result, TimeSpan Elapsed)> RunDailyAsync(BarPackage package)
    {
        var started = TimeProvider.System.GetTimestamp();
        var result = await package.Folder.RunAsync(DailyBackup, [], Cancellation);
        return (result, TimeProvider.System.GetElapsedTime(started));
    }

    private static string[] Backups(BarPackage package) => Directory.GetFiles(package.Folder.Backups);

    // Sem o arquivo, nenhum acesso.
    private static async Task<string[]> AccessesAsync(BarPackage package) =>
        (await package.ComposeAsync(Cancellation, "exec", "-T", "caddy", "sh", "-c", $"[ ! -e {AccessLog} ] || cat {AccessLog}"))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static IEnumerable<string> Fields(JsonElement element) => element.EnumerateObject().Select(field => field.Name);

    private static string[] EnvExceptImage(BarPackage package) =>
        [.. File.ReadAllLines(package.Folder.EnvFile).Where(line => !line.StartsWith("JUKER_IMAGE=", StringComparison.Ordinal))];
}
