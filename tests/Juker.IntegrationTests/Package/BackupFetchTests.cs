using System.Runtime.Versioning;
using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.IntegrationTests.Package.Backblaze;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>buscar-copias.sh buscar</c>: o que ele traz, o que recusa, o que apaga e o sinal que dá.</summary>
[Trait("Category", "Integration")]
[Collection(PersonComputerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class BackupFetchTests(SharedPersonComputer computer)
{
    private const string Intruder = "invadida";

    private static readonly (string Kind, string Body) Good = ("", "");
    private static readonly (string Kind, string Body) Search = ("fail", "busca");
    private static readonly (string Kind, string Body) Refused = ("fail", "recusada");
    private static readonly (string Kind, string Body) Old = ("fail", "velha");

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Buscar_traz_todas_as_que_faltam_so_para_a_pessoa_e_na_segunda_vez_nada()
    {
        // Dadas quatro cópias no B2, uma delas enviada 20 horas depois de feita, e uma lista que vem em pedaços
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile[] copies = [BackupFile.From(0.5), BackupFile.From(1.5), BackupFile.From(5), BackupFile.From(20)];
        foreach (var copy in copies)
        {
            owner.Send(copy, copy == copies[2] ? TimeSpan.FromHours(20) : TimeSpan.Zero);
        }

        owner.B2.PageSize = 2;
        (await owner.FetchAsync()).ShouldSucceed();

        // Então vêm todas, inteiras, e só a pessoa lê
        await ShouldHaveAsync(owner, copies);
        (await owner.ShellAsync($"stat -c %a {owner.Copies}")).Should().Be("700");
        owner.SearchPings.Should().Equal(Good);

        // Quando busca de novo, então não traz nada, e o sinal continua bom
        var before = await owner.SnapshotAsync(except: ".config");
        var downloads = Downloads(owner);
        owner.B2.HasCompactJson = true;
        (await owner.FetchAsync()).ShouldSucceed();
        Downloads(owner).Should().Be(downloads);
        (await owner.SnapshotAsync(except: ".config")).Should().Equal(before);
        owner.SearchPings.Should().Equal(Good, Good);
        owner.Signals.PingsOf(owner.CopyCheck).Should().BeEmpty("o sinal da cópia é do servidor");
        owner.B2.Calls.Should().NotContain(call => call.Operation == FakeBackblaze.UnknownOperation);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Buscar_acha_a_escondida_e_a_regravada_entre_as_versoes_e_recusa_as_forjadas()
    {
        // Dado um servidor invadido, que só tem a chave que grava
        await using var owner = await BackupOwner.InstalledAsync(computer);
        var now = TimeProvider.System.GetUtcNow();
        BackupFile fresh = BackupFile.From(0.5), hidden = BackupFile.From(2), rewritten = BackupFile.From(3);
        foreach (var copy in (BackupFile[])[fresh, hidden, rewritten])
        {
            owner.Send(copy);
        }

        // Ele escondeu uma cópia, regravou outra duas vezes com outros bytes, e forjou quatro com os bytes certos e a data a mais de um dia do envio
        owner.B2.HideFile(owner.Bucket(), hidden.Name, now);
        owner.B2.AddFile(owner.Bucket(), rewritten.Name, RandomNumberGenerator.GetBytes(50_000), rewritten.At.AddHours(2));
        owner.B2.AddFile(owner.Bucket(), rewritten.Name, [], rewritten.At.AddHours(20));
        var bytes = RandomNumberGenerator.GetBytes(50_000);
        owner.B2.AddFile(owner.Bucket(), BackupFile.NameOf("2099-01-01-0430", bytes), bytes, now);
        owner.Send(BackupFile.From(30), TimeSpan.FromDays(30));
        owner.Send(BackupFile.From(10), TimeSpan.FromHours(28));
        owner.Send(BackupFile.From(9), TimeSpan.FromHours(-28));

        await owner.FetchAsync();

        // Então só as verdadeiras chegam, com os bytes de antes, e a recusa vira um aviso
        await ShouldHaveAsync(owner, fresh, hidden, rewritten);
        owner.SearchPings.Should().Equal(Refused);

        // E as verdadeiras não são trazidas de novo
        owner.Signals.Forget();
        BackupFile[] real = [fresh, hidden, rewritten];
        var good = owner.B2.Versions.Where(version => real.Any(
            copy => string.Equals(copy.Name, version.Name, StringComparison.Ordinal) && copy.Content.AsSpan().SequenceEqual(version.Content))).ToList();
        var calls = owner.B2.Calls.Count;
        await owner.FetchAsync();
        await ShouldHaveAsync(owner, fresh, hidden, rewritten);
        owner.B2.Calls.Skip(calls).Should().NotContain(call => call.Operation == FakeBackblaze.DownloadOperation && good.Exists(version => call.Fields.Contains(version.Id)));
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-03")]
    public async Task So_nome_no_formato_certo_vira_arquivo_e_sempre_dentro_da_pasta()
    {
        // Dados nomes que um servidor invadido poderia mandar, um de cada vez, ao lado de uma cópia boa
        await using var owner = await BackupOwner.InstalledAsync(computer);
        var bytes = RandomNumberGenerator.GetBytes(50_000);
        var right = BackupFile.From(0.6, bytes).Name;
        var fresh = BackupFile.From(0.5);
        owner.Send(fresh);
        (await owner.FetchAsync()).ShouldSucceed();
        var before = await owner.SnapshotAsync(except: ".config");

        foreach (var name in StrangeNames(right, owner.Home))
        {
            owner.B2.Empty();
            owner.Signals.Forget();
            owner.Send(fresh);
            owner.B2.AddFile(owner.Bucket(), name, bytes, TimeProvider.System.GetUtcNow());

            await owner.FetchAsync();

            // Então nada é gravado, na pasta ou fora dela, e a recusa vira aviso
            (await owner.SnapshotAsync(except: ".config")).Should().Equal(before, "o nome foi '{0}'", name);
            owner.SearchPings.Should().Equal([Refused], "o nome foi '{0}'", name);
        }

        (await owner.LinesAsync($"find {owner.Home} -name {Intruder}")).Should().BeEmpty();

        // E o mesmo conteúdo, com o nome certo, entra
        owner.B2.AddFile(owner.Bucket(), right, bytes, TimeProvider.System.GetUtcNow());
        await owner.FetchAsync();
        (await owner.CopiesHereAsync()).Should().ContainKey(right);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Copia_estragada_ou_cortada_no_caminho_nao_fica_e_vem_inteira_na_vez_seguinte()
    {
        await using var owner = await BackupOwner.InstalledAsync(computer);
        var (kept, copy) = (BackupFile.From(1.5), BackupFile.From(0.5));
        await owner.PutCopyAsync(kept);
        owner.Send(copy);

        // Quando um byte muda no caminho, então ela é recusada
        owner.B2.OnTheWay = content => [(byte)~content[0], .. content[1..]];
        await owner.FetchAsync();
        await ShouldHaveAsync(owner, kept);
        owner.SearchPings.Should().Equal(Refused);

        // Quando a conexão cai na metade, então também não fica nada, nem o pedaço
        owner.Signals.Forget();
        (owner.B2.OnTheWay, owner.B2.CutsDownloads) = (null, true);
        await owner.FetchAsync();
        await ShouldHaveAsync(owner, kept);
        owner.SearchPings.Should().ContainSingle().Which.Should().BeOneOf(Search, Refused);

        // Quando o programa morre na metade, então a vez seguinte limpa e traz
        owner.Signals.Forget();
        owner.B2.CutsDownloads = false;
        await owner.FetchAndDieAsync();
        (await owner.FetchAsync()).ShouldSucceed();
        await ShouldHaveAsync(owner, kept, copy);
        owner.SearchPings.Should().Equal(Good);
    }

    [Theory]
    [InlineData(FakeBackblaze.AuthorizeOperation, 503, "service_unavailable")]
    [InlineData(FakeBackblaze.AuthorizeOperation, 401, "unauthorized")]
    [InlineData(FakeBackblaze.ListOperation, 503, "service_unavailable")]
    [InlineData(FakeBackblaze.DownloadOperation, 403, "download_cap_exceeded")]
    [InlineData("fora do ar", 0, "")]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task B2_fora_nao_da_sinal_bom_nao_mexe_nas_daqui_e_no_dia_seguinte_da_certo(string operation, int status, string code)
    {
        // Dada uma cópia de ontem aqui, e a de hoje no B2, que não responde
        await using var owner = await BackupOwner.InstalledAsync(computer);
        var (here, copy) = (BackupFile.From(1.2), BackupFile.From(0.2));
        await owner.PutCopyAsync(here);
        owner.Send(copy);
        if (status == 0)
        {
            await owner.SetAddressAsync("http://127.0.0.1:9");
        }
        else
        {
            owner.B2.Fail(operation, status, code);
        }

        var result = await owner.FetchAsync();

        // Então a de ontem fica, mas não faz as vezes da que não veio
        await ShouldHaveAsync(owner, here);
        owner.SearchPings.Should().Equal(Search);
        result.Screen.Should().NotBeNullOrWhiteSpace("o registro diz o que houve");

        // E no dia seguinte vem
        owner.B2.Recover();
        await owner.SetAddressAsync(owner.B2.AddressFromContainer);
        (await owner.FetchAsync()).ShouldSucceed();
        await ShouldHaveAsync(owner, here, copy);
        owner.SearchPings.Should().Equal(Search, Good);
    }

    [Theory]
    [InlineData(1.9, true)]
    [InlineData(3.0, false)]
    [InlineData(null, false)]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Sem_copia_nova_ha_dois_dias_o_sinal_e_de_falha_mesmo_sem_nenhum_erro(double? daysAgo, bool isGood)
    {
        await using var owner = await BackupOwner.InstalledAsync(computer);
        if (daysAgo is { } days)
        {
            owner.Send(BackupFile.From(days));
        }

        await owner.FetchAsync();

        owner.SearchPings.Should().Equal(isGood ? Good : Old);
        (await owner.CopiesHereAsync()).Should().HaveCount(daysAgo is null ? 0 : 1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:UT-01")]
    public async Task Prazo_deixa_as_de_ate_21_dias_e_nao_toca_no_que_nao_e_copia()
    {
        // Dadas cópias de 1 a 40 dias aqui, todas gravadas agora, e dois arquivos da pessoa
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile[] stay = [BackupFile.From(1), BackupFile.From(5), BackupFile.From(20), BackupFile.From(20.9)];
        BackupFile[] leave = [BackupFile.From(22.1), BackupFile.From(30), BackupFile.From(40)];
        foreach (var copy in (BackupFile[])[.. stay, .. leave])
        {
            await owner.PutCopyAsync(copy);
        }

        await owner.PutAsync($"{owner.Copies}/notas.txt", "notas"u8.ToArray());
        await owner.PutAsync($"{owner.Copies}/juker-2020-01-01-0430.dump", "aberta pela pessoa"u8.ToArray());

        // E uma de 22 dias que a limpeza do B2 ainda não apagou
        owner.Send(BackupFile.From(22.2));

        (await owner.FetchAsync()).ShouldSucceed();

        // Então só saem as de mais de 21 dias
        string[] expected = [.. stay.Select(copy => copy.Name), "notas.txt", "juker-2020-01-01-0430.dump"];
        (await owner.CopiesHereAsync()).Keys.Should().BeEquivalentTo(expected);

        // E a do B2 não vai e volta todo dia
        var downloads = Downloads(owner);
        (await owner.FetchAsync()).ShouldSucceed();
        Downloads(owner).Should().Be(downloads);
        (await owner.CopiesHereAsync()).Keys.Should().BeEquivalentTo(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0061:UT-01")]
    public async Task A_copia_mais_nova_nunca_some_mesmo_velha(bool isNewestInB2)
    {
        // Dado um servidor parado há 25 dias ou mais
        await using var owner = await BackupOwner.InstalledAsync(computer);
        BackupFile newest = BackupFile.From(25), second = BackupFile.From(26), third = BackupFile.From(40);
        await owner.PutCopyAsync(second);
        await owner.PutCopyAsync(third);
        if (isNewestInB2)
        {
            owner.Send(newest);
        }
        else
        {
            await owner.PutCopyAsync(newest);
        }

        await owner.FetchAsync();

        await ShouldHaveAsync(owner, newest);
        owner.SearchPings.Should().Equal(Old);
    }

    // Um de cada tipo: caminho, formato errado, data ou hora impossível, comando, opção de programa e letra de fora do contrato.
    private static string[] StrangeNames(string right, string home)
    {
        var (date, hash) = (right["juker-".Length.."juker-AAAA-MM-DD-HHMM".Length], right[^("0".Length * 64 + ".dump.age".Length)..^".dump.age".Length]);
        var today = date[..10];
        return
        [
            "../../.bashrc",
            $"../{right}",
            $"../juker-copias/{right}",
            $"{home}/{right}",
            $"/{right}",
            $"{right}/../../.profile",
            $"pasta/{right}",
            $"juker-{date}.dump.age",
            $"juker-{date}-.dump.age",
            $"juker-{date}-{hash[..63]}.dump.age",
            $"juker-{date}-{hash}0.dump.age",
            $"juker-{date}-{hash.ToUpperInvariant()}.dump.age",
            $"juker-{date}-{hash}.dump",
            $"juker-{date}-{hash}.dump.age.sh",
            $"outro-{date}-{hash}.dump.age",
            $"juker-2027-02-30-0430-{hash}.dump.age",
            $"juker-2027-13-01-0430-{hash}.dump.age",
            $"juker-{today}-2460-{hash}.dump.age",
            $"juker-{today}-0961-{hash}.dump.age",
            $" {right}",
            $"{right} ",
            $"-{right}",
            "-rf",
            $"juker-$(touch {Intruder})-{hash}.dump.age",
            $"juker-a[$(touch {Intruder})]-01-01-0430-{hash}.dump.age",
            $"juker-{date}-{hash}\";touch {Intruder};\".dump.age",
            $"juker-{date}-{hash}\\n.dump.age",
            $"juker-{date}-{hash}.dump.agé",
            "*",
        ];
    }

    private static int Downloads(BackupOwner owner) => owner.B2.Calls.Count(call => string.Equals(call.Operation, FakeBackblaze.DownloadOperation, StringComparison.Ordinal));

    // Exatamente estas, com os bytes de quando foram feitas e só para a pessoa. Nenhum pedaço, nem escondido.
    private static async Task ShouldHaveAsync(BackupOwner owner, params BackupFile[] copies)
    {
        var here = await owner.CopiesHereAsync();
        here.Should().BeEquivalentTo(copies.ToDictionary(copy => copy.Name, copy => ("600", copy.Hash), StringComparer.Ordinal));
    }
}
