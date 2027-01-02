using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O que o <c>preparar-servidor.sh</c> deixa pronto para a cópia da madrugada: o horário e o programa que cifra.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class BackupTimerTests
{
    private const string Script = "/codigo/deploy/servidor/preparar-servidor.sh";
    private const string Units = "/etc/systemd/system";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-04")]
    public async Task Copia_roda_as_0430_uma_vez_por_dia_e_recupera_a_hora_perdida()
    {
        // Dado um servidor preparado
        await using var server = await UbuntuServer.StartAsync("limpo", Cancellation);
        await PrepareAsync(server);

        // Quando o systemd lê o que ficou gravado, então ele entende tudo, sem ressalva. É o do Ubuntu do servidor, e não o desta máquina,
        // que leria também as unidades dela. O caminho do script só existe no servidor
        var units = await server.ShellAsync(
            $"cd {Units} && sed -i 's|^ExecStart=.*|ExecStart=/bin/true|' juker-copia.service && tar -c juker-copia.timer juker-copia.service | base64",
            Cancellation);
        var verified = await VerifyAsync(units);
        verified.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", verified.Screen);
        verified.Screen.Trim().Should().BeEmpty("uma linha que o systemd não entende é ignorada, e o horário ficaria pela metade");

        // E uma linha errada em qualquer um dos dois apareceria
        foreach (var unit in (string[])["juker-copia.timer", "juker-copia.service"])
        {
            (await VerifyAsync(units, $"sed -i '/^\\[Unit\\]/a Inventada=1' {unit}")).Screen.Should().Contain(unit).And.Contain("Inventada");
        }

        // E há um horário só: 04:30 em São Paulo, que é 07:30 em UTC, em três dias seguidos
        var timer = await server.LinesAsync($"sed -n '/^\\[Timer\\]/,/^\\[/p' {Units}/juker-copia.timer | grep =", Cancellation);
        var when = timer.Where(line => line.StartsWith("On", StringComparison.Ordinal)).Should().ContainSingle().Subject;
        when.Should().StartWith("OnCalendar=");
        var calendar = await SharedPersonComputer.RunApartAsync(
            $"LC_ALL=C TZ=UTC systemd-analyze calendar --base-time='2027-01-02 12:00:00 UTC' --iterations=3 '{when["OnCalendar=".Length..]}'", Cancellation);
        calendar.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", calendar.Screen);
        Moment().Matches(calendar.Output).Select(match => match.Value)
            .Should().Equal("2027-01-03 07:30:00 UTC", "2027-01-04 07:30:00 UTC", "2027-01-05 07:30:00 UTC");

        // E com o servidor desligado na hora, ela roda quando ele liga. Atraso sorteado a tiraria do horário
        timer.Should().ContainSingle(line => line.StartsWith("Persistent=", StringComparison.Ordinal))
            .Which.Should().BeOneOf("Persistent=true", "Persistent=yes", "Persistent=1", "Persistent=on");
        timer.Should().NotContain(line => line.StartsWith("RandomizedDelaySec=", StringComparison.Ordinal));

        // E ele está ligado desde já
        (await server.LinesAsync("cat /falso/estado/unidades-ligadas", Cancellation)).Should().Contain("juker-copia.timer");
    }

    [Theory]
    [InlineData("limpo")]
    [InlineData("em-uso")]
    [Trait("Spec", "SPEC-0061:UT-04")]
    public async Task Servidor_ganha_o_age_para_cifrar_e_de_novo_nada_muda(string world)
    {
        // Dado um servidor sem o age
        await using var server = await UbuntuServer.StartAsync(world, Cancellation);
        (await server.LinesAsync("cat /falso/estado/pacotes", Cancellation)).Should().NotContain("age");

        // Quando é preparado, então ele está instalado
        await PrepareAsync(server);
        (await server.LinesAsync("cat /falso/estado/pacotes", Cancellation)).Should().ContainSingle(
            package => package == "age", "sem ele a cópia não pode ser cifrada");

        // Quando é preparado de novo, então ninguém pede outra instalação
        await server.ShellAsync(": > /falso/estado/chamadas", Cancellation);
        await PrepareAsync(server);
        (await server.LinesAsync("grep '^apt-get ' /falso/estado/chamadas || true", Cancellation)).Should().BeEmpty();
    }

    private static Task<ScriptResult> VerifyAsync(string units, string change = "true") => SharedPersonComputer.RunApartAsync(
        $"set -e; cd {Units}; base64 -d | tar -x --no-same-owner; {change}; systemd-analyze verify --man=no {Units}/juker-copia.timer {Units}/juker-copia.service",
        Cancellation,
        units);

    private static async Task PrepareAsync(UbuntuServer server)
    {
        var result = await server.RunAsync(Script, Cancellation, PublisherAnswers.All);
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
    }

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} UTC", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Moment();
}
