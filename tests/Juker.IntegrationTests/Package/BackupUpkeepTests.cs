using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Package.Backblaze;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>As cópias que já estão no computador: quais ficam, quais vencem, e a idade que conta para o sinal.</summary>
[Trait("Category", "Integration")]
[Collection(PersonComputerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class BackupUpkeepTests(SharedPersonComputer computer)
{
    // Os prazos são conferidos com esta folga. O nome da cópia só tem os minutos, e o teste leva alguns segundos.
    private static readonly TimeSpan Little = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan TwoDays = TimeSpan.FromDays(2);
    private static readonly TimeSpan TwentyOneDays = TimeSpan.FromDays(21);

    private static readonly (string Kind, string Body) Good = ("", "");
    private static readonly (string Kind, string Body) Search = ("fail", "busca");
    private static readonly (string Kind, string Body) Old = ("fail", "velha");

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-01")]
    public async Task Prazo_deixa_as_de_ate_21_dias_e_nao_toca_no_que_nao_e_copia()
    {
        // Dadas cópias de 1 a 40 dias aqui, todas gravadas agora, e dois arquivos da pessoa
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile[] stay = [BackupFile.From(1), BackupFile.From(5), BackupFile.From(TwentyOneDays - Little)];
        BackupFile[] leave = [BackupFile.From(TwentyOneDays + Little), BackupFile.From(30), BackupFile.From(40)];
        foreach (var copy in (BackupFile[])[.. stay, .. leave])
        {
            await owner.PutCopyAsync(copy);
        }

        await owner.PutAsync($"{owner.Copies}/notas.txt", "notas"u8.ToArray());
        await owner.PutAsync($"{owner.Copies}/juker-2020-01-01-0430.dump", "aberta pela pessoa"u8.ToArray());

        // E uma vencida que a limpeza do B2 ainda não apagou
        owner.Send(BackupFile.From(TwentyOneDays + Little + Little));

        (await owner.FetchAsync()).ShouldSucceed();

        // Então só saem as de mais de 21 dias
        string[] expected = [.. stay.Select(copy => copy.Name), "notas.txt", "juker-2020-01-01-0430.dump"];
        (await owner.CopiesHereAsync()).Keys.Should().BeEquivalentTo(expected);

        // E a do B2 não vai e volta todo dia
        (await owner.FetchAsync()).ShouldSucceed();
        owner.B2.Calls.Should().NotContain(call => call.Operation == FakeBackblaze.DownloadOperation);
        (await owner.CopiesHereAsync()).Keys.Should().BeEquivalentTo(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-01")]
    public async Task Prazo_vale_tambem_quando_o_B2_nao_atende_e_a_mais_nova_fica()
    {
        // Dadas cópias vencidas e outras não, e uma nova no B2
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile[] stay = [BackupFile.From(1), BackupFile.From(10)];
        BackupFile[] leave = [BackupFile.From(TwentyOneDays + Little), BackupFile.From(22), BackupFile.From(29), BackupFile.From(33), BackupFile.From(40)];
        owner.Send(BackupFile.From(0.2));
        (string Operation, int Status, (string Kind, string Body)[] Signals)[] failures =
        [
            (FakeBackblaze.AuthorizeOperation, 401, [Search]),
            (FakeBackblaze.AuthorizeOperation, 503, []),
            (FakeBackblaze.ListOperation, BackupOwner.NeverAnswers, []),
            (FakeBackblaze.DownloadOperation, 503, []),
            (BackupOwner.NoConnection, 0, []),
        ];

        foreach (var (operation, status, signals) in failures)
        {
            foreach (var copy in (BackupFile[])[.. stay, .. leave])
            {
                await owner.PutCopyAsync(copy);
            }

            owner.Signals.Forget();
            await owner.BreakAsync(operation, status);

            (await owner.FetchAsync()).ShouldFail();

            // Então as vencidas saem do mesmo jeito: o aviso de privacidade promete o prazo, com ou sem o B2
            (await owner.CopiesHereAsync()).Keys.Should().BeEquivalentTo(stay.Select(copy => copy.Name), "a falha foi {0} {1}", operation, status);
            owner.SearchPings.Should().Equal(signals, "a falha foi {0} {1}", operation, status);
            await owner.RepairAsync();
        }

        // E quando todas passaram do prazo, a mais nova fica, com o sinal de velha
        await owner.ShellAsync($"rm {owner.Copies}/juker-*");
        BackupFile newest = BackupFile.From(25), old = BackupFile.From(40);
        await owner.PutCopyAsync(newest);
        await owner.PutCopyAsync(old);
        owner.Signals.Forget();
        await owner.BreakAsync(BackupOwner.NoConnection);
        (await owner.FetchAsync()).ShouldFail();
        await owner.ShouldHaveAsync(newest);
        owner.SearchPings.Should().Equal(Old);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-01")]
    public async Task A_mais_nova_que_conta_e_a_que_acabou_de_chegar()
    {
        // Dado um servidor parado há 25 dias, com a última cópia dele ainda no B2
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile newest = BackupFile.From(25), second = BackupFile.From(26), third = BackupFile.From(40);
        await owner.PutCopyAsync(second);
        await owner.PutCopyAsync(third);
        owner.Send(newest);

        await owner.FetchAsync();

        // Então primeiro ela vem, e depois as outras vencem
        await owner.ShouldHaveAsync(newest);
        owner.SearchPings.Should().Equal(Old);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Sem_copia_de_ate_2_dias_o_sinal_e_de_falha_mesmo_sem_nenhum_erro()
    {
        // Sem nenhuma, e depois com uma que passou dos 2 dias por pouco
        await using var owner = await BackupOwner.InstalledAsync(computer);
        (await owner.FetchAsync()).ShouldFail();
        var late = BackupFile.From(TwoDays + Little);
        owner.Send(late);
        (await owner.FetchAsync()).ShouldFail();
        owner.SearchPings.Should().Equal(Old, Old);

        // Por pouco antes dos 2 dias, o sinal é bom
        var inTime = BackupFile.From(TwoDays - Little);
        owner.Send(inTime);
        (await owner.FetchAsync()).ShouldSucceed();
        owner.SearchPings.Should().Equal(Old, Old, Good);
        await owner.ShouldHaveAsync(late, inTime);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task A_mais_nova_estragada_no_disco_e_trazida_de_novo_na_mesma_busca()
    {
        // Dadas duas cópias boas no B2, e a mais nova daqui com um byte trocado
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile newest = BackupFile.From(0.5), older = BackupFile.From(1.5);
        owner.Send(newest);
        owner.Send(older);
        await owner.PutCopyAsync(older);
        await owner.PutDamagedCopyAsync(newest);

        (await owner.FetchAsync()).ShouldSucceed();

        await owner.ShouldHaveAsync(newest, older);
        owner.SearchPings.Should().Equal(Good);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Estragada_que_nao_da_para_trazer_nao_conta_como_copia_para_o_sinal()
    {
        // Dada a mais nova estragada aqui, que já não está no B2, e uma boa de ontem
        await using var owner = await BackupOwner.InstalledAsync(computer);
        await owner.PutDamagedCopyAsync(BackupFile.From(0.5));
        await owner.PutCopyAsync(BackupFile.From(1.2));

        // Então quem conta é a boa
        (await owner.FetchAsync()).ShouldSucceed();
        owner.SearchPings.Should().Equal(Good);

        // Com a boa de 3 dias atrás, as duas mais novas estragadas não escondem que ela é velha, com o B2 no ar ou fora
        await owner.ShellAsync($"rm -f {owner.Copies}/juker-*");
        var good = BackupFile.From(3);
        await owner.PutCopyAsync(good);
        foreach (var operation in (string[])["", BackupOwner.NoConnection])
        {
            await owner.PutDamagedCopyAsync(BackupFile.From(0.5));
            await owner.PutDamagedCopyAsync(BackupFile.From(1));
            owner.Signals.Forget();
            if (operation.Length > 0)
            {
                await owner.BreakAsync(operation);
            }

            (await owner.FetchAsync()).ShouldFail();
            owner.SearchPings.Should().Equal([Old], "o B2 estava '{0}'", operation);
            (await owner.CopiesHereAsync()).Should().Contain(good.Name, ("600", good.Hash));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-01")]
    public async Task Estragada_nunca_faz_vencer_a_boa_mais_nova()
    {
        // Dadas a mais nova estragada, que já não está no B2, e duas boas que passaram do prazo
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile good = BackupFile.From(25), old = BackupFile.From(30);
        await owner.PutDamagedCopyAsync(BackupFile.From(1));
        await owner.PutCopyAsync(good);
        await owner.PutCopyAsync(old);

        (await owner.FetchAsync()).ShouldFail();

        // Então a última que abre continua aqui
        var here = await owner.CopiesHereAsync();
        here.Should().Contain(good.Name, ("600", good.Hash)).And.NotContainKey(old.Name);
        owner.SearchPings.Should().Equal(Old);
    }
}
