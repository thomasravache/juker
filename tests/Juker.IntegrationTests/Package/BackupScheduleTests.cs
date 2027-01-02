using System.Globalization;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O relógio que o <c>instalar</c> deixa no computador, lido e rodado pelo systemd de verdade.</summary>
[Trait("Category", "Integration")]
[Collection(PersonComputerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class BackupScheduleTests(SharedPersonComputer computer)
{
    private const string Stamps = "~/.local/share/systemd/timers";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-04")]
    public async Task Busca_roda_uma_vez_por_dia_e_ao_ligar_o_computador_recupera_a_hora_perdida()
    {
        // Dado um computador com as cópias ligadas
        await using var owner = await BackupOwner.InstalledAsync(computer, keepsClock: true);

        // Quando o systemd lê o que ficou gravado, então há um relógio só, ligado, e ele entende cada linha
        var timer = (await owner.LinesAsync("cd ~/.config/systemd/user && find . -maxdepth 1 -name '*.timer' -type f -printf '%f\\n'")).Should().ContainSingle().Subject;
        (await owner.ShellAsync($"systemctl --user is-enabled {timer}; systemctl --user is-active {timer}")).Should().Be("enabled\nactive");
        (await owner.ShellAsync($"systemd-analyze --user verify --man=no ~/.config/systemd/user/{timer} 2>&1")).Should().BeEmpty();

        // E ele toca uma vez por dia
        (await owner.ShellAsync($"systemctl --user show {timer} --property TimersMonotonic --value")).Should().BeEmpty();
        var calendars = await owner.LinesAsync($"systemctl --user show {timer} --property TimersCalendar --value");
        var calendar = Calendar().Match(calendars.Should().ContainSingle().Subject).Groups["when"].Value;
        var times = Moment().Matches(await owner.ShellAsync($"LC_ALL=C TZ=UTC systemd-analyze calendar --base-time='2027-01-02 12:00:00 UTC' --iterations=4 '{calendar}'"))
            .Select(match => DateTime.Parse(match.Value, CultureInfo.InvariantCulture)).ToList();
        times.Should().HaveCount(4);
        times.Zip(times.Skip(1), (one, next) => next - one).Should().OnlyContain(distance => distance == TimeSpan.FromDays(1));

        // Dado que ele ficou desligado dois dias, com uma cópia nova no B2
        var copy = BackupFile.From(0.5);
        owner.Send(copy);
        await computer.ShellAsync($"systemctl stop user@{owner.UserId}.service", Cancellation);
        owner.Signals.Forget();
        (await owner.LinesAsync($"ls {Stamps} 2> /dev/null || true")).Should().Contain($"stamp-{timer}", "com Persistent=true, o systemd guarda a hora da última vez");
        await owner.ShellAsync($"touch -d '2 days ago' {Stamps}/stamp-{timer}");

        // Quando liga, então a busca roda sozinha, sem ninguém chamar
        await computer.ShellAsync($"systemctl start user@{owner.UserId}.service", Cancellation);
        await Eventually.UntilAsync("o sinal da busca", () => Task.FromResult(owner.SearchPings.Count > 0), TimeSpan.FromSeconds(60), Cancellation);
        owner.SearchPings.Should().Equal(("", ""));
        (await owner.CopiesHereAsync()).Should().ContainSingle().Which.Key.Should().Be(copy.Name);

        // E o registro do systemd não guarda nenhum segredo
        var journal = await computer.ShellAsync($"journalctl --no-pager --output cat _UID={owner.UserId}", Cancellation);
        journal.Should().NotBeEmpty();
        owner.ShouldHideSecrets(journal, "o registro do systemd");
    }

    [GeneratedRegex("OnCalendar=(?<when>[^;]+?) ;", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Calendar();

    // O horário na hora de Londres: sozinho na linha do próximo toque, ou depois do dele na do lugar
    [GeneratedRegex(@"(?<=(Next elapse|Iter(ation)? #\d+|Iteration \d+): \w{3} )\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Moment();
}
