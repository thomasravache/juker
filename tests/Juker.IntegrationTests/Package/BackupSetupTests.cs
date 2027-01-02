using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Package.Backblaze;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>buscar-copias.sh instalar</c>: o que ele cria no B2, o que guarda no computador e o que nunca guarda.</summary>
[Trait("Category", "Integration")]
[Collection(PersonComputerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class BackupSetupTests(SharedPersonComputer computer)
{
    private const string WrongPassword = "outra senha qualquer";

    private static readonly string[] ServerVariables = ["COPIA_CHAVE_PUBLICA", "COPIA_B2_BALDE", "COPIA_B2_CHAVE_ID", "COPIA_B2_CHAVE", "COPIA_SINAL_URL"];

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Instalar_cria_o_balde_com_as_regras_e_duas_chaves_com_um_poder_cada()
    {
        // Dada uma conta do B2 que já tem outro balde
        await using var owner = await BackupOwner.StartAsync(computer);
        owner.B2.AddBucket("fotos-da-familia");

        var install = await owner.InstallAsync();

        // Então há um balde privado só das cópias: 14 dias de trava que ninguém encurta, e a limpeza com 22
        install.ShouldSucceed();
        var bucket = owner.B2.Buckets.Should().HaveCount(2).And.Subject.Single(bucket => !string.Equals(bucket.Name, "fotos-da-familia", StringComparison.Ordinal));
        bucket.Type.Should().Be("allPrivate");
        bucket.HasFileLock.Should().BeTrue();
        bucket.Retention.Should().Be(new B2Retention("compliance", 14, "days"));
        var rule = bucket.Rules.Should().ContainSingle().Subject;
        (rule.HideAfter, rule.DeleteAfter).Should().Be((21, 1));
        BackupFile.From(1).Name.Should().StartWith(rule.Prefix, "a limpeza vale para as cópias");

        // E duas chaves, cada uma só desse balde: uma que só grava e outra que só lê
        owner.B2.Keys.Should().HaveCount(2).And.OnlyContain(key => key.Buckets != null && key.Buckets.Count == 1 && key.Buckets[0] == bucket.Id);
        var writes = owner.B2.Keys.Should().ContainSingle(key => key.Can("writeFiles")).Subject;
        writes.Capabilities.Should().Equal("writeFiles");
        var reads = owner.B2.Keys.Should().ContainSingle(key => key.Can("readFiles")).Subject;
        reads.Capabilities.Should().BeEquivalentTo("listFiles", "readFiles");
        owner.B2.Calls.Should().NotContain(call => call.Operation == FakeBackblaze.UnknownOperation);

        // E as cinco linhas do servidor estão num arquivo só da pessoa, com a chave que grava, e nunca a que lê
        var (file, values) = await owner.ServerLinesAsync();
        values.Keys.Should().BeEquivalentTo(ServerVariables);
        values["COPIA_CHAVE_PUBLICA"].Should().MatchRegex("^age1[0-9a-z]{58}$");
        values["COPIA_B2_BALDE"].Should().Be(bucket.Name);
        values["COPIA_B2_CHAVE_ID"].Should().Be(writes.Id);
        values["COPIA_B2_CHAVE"].Should().Be(writes.Secret);
        values["COPIA_SINAL_URL"].Should().Be(owner.Signals.AddressFromContainer(owner.CopyCheck));
        (await owner.ShellAsync($"cat '{file}'")).Should().NotContain(reads.Secret).And.NotContain(owner.SearchCheck);

        // E a tela diz onde estão esse arquivo, que é para apagar, e a chave, que é para guardar no cofre
        InHome(install.Screen, owner).Should().Contain(InHome(file, owner)).And.Contain(InHome(await owner.IdentityAsync(), owner));
        install.Screen.Should().MatchRegex("(?i)apag").And.MatchRegex("(?i)cofre").And.MatchRegex("(?i)chave mestra");
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Instalar_pede_a_chave_mestra_uma_vez_nao_a_guarda_e_so_a_pessoa_le_o_que_ficou()
    {
        await using var owner = await BackupOwner.StartAsync(computer);

        var install = await owner.InstallAsync();

        install.ShouldSucceed();
        install.Asked.Should().ContainSingle(question => question == ComputerQuestions.MasterKey);

        // Então a chave mestra não está em lugar nenhum, nem do jeito que o HTTP a leva, e a que abre as cópias só existe cifrada
        var master = owner.B2.Master;
        string[] never = [master.Secret, Convert.ToBase64String(Encoding.UTF8.GetBytes($"{master.Id}:{master.Secret}")), "AGE-SECRET-KEY-", owner.Password];
        foreach (var secret in never)
        {
            (await owner.LinesAsync($"grep -rlaF -- '{secret}' ~ /tmp /var/tmp /dev/shm /run/user/{owner.UserId} 2> /dev/null || true"))
                .Should().BeEmpty("nada que comece com {0} fica num arquivo", secret[..6]);
        }

        await owner.IdentityAsync();

        // E o que ficou é só da pessoa
        (await owner.LinesAsync($"find {owner.Settings} -type d -not -perm 700 -o -type f -not -perm 600")).Should().BeEmpty();
        (await owner.LinesAsync($"find {owner.Settings} -type f")).Should().NotBeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Instalar_com_a_chave_mestra_errada_para_diz_e_deixa_tentar_de_novo()
    {
        await using var owner = await BackupOwner.StartAsync(computer);

        var wrong = await owner.RunAsync(["instalar"], owner.Answers(masterKey: $"K005{RandomNumberGenerator.GetHexString(27)}"));

        wrong.ShouldFail();
        wrong.Screen.Should().MatchRegex("(?i)chave mestra");
        owner.B2.Buckets.Should().BeEmpty();
        owner.B2.Keys.Should().BeEmpty();

        // E a segunda tentativa não acha que já está instalado
        (await owner.InstallAsync()).ShouldSucceed();
        owner.B2.Buckets.Should().ContainSingle();
        (await owner.ServerLinesAsync()).Values.Keys.Should().BeEquivalentTo(ServerVariables);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Instalar_recusa_a_senha_vazia_antes_de_mexer_no_B2()
    {
        // O age, sem senha, inventaria uma e a mostraria na tela
        await using var owner = await BackupOwner.StartAsync(computer);

        var empty = await owner.RunAsync(["instalar"], owner.Answers(password: ""));

        empty.ShouldFail();
        empty.Screen.Should().MatchRegex("(?i)senha").And.NotContain("using autogenerated passphrase");
        owner.B2.Buckets.Should().BeEmpty();
        owner.B2.Keys.Should().BeEmpty();

        // E com uma senha de verdade, instala
        (await owner.InstallAsync()).ShouldSucceed();
        owner.B2.Buckets.Should().ContainSingle();
    }

    [Theory]
    [InlineData("b2_create_bucket")]
    [InlineData("b2_update_bucket")]
    [InlineData("b2_create_key")]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Instalacao_cortada_pelo_B2_no_meio_nao_vale_como_pronta(string operation)
    {
        await using var owner = await BackupOwner.StartAsync(computer);
        owner.B2.Fail(operation, 503, "service_unavailable");

        (await owner.InstallAsync()).ShouldFail();

        // Quando o B2 volta, então instalar de novo termina: a trava, a limpeza e as duas chaves estão lá, e a busca funciona
        owner.B2.Recover();
        (await owner.InstallAsync()).ShouldSucceed();
        var name = (await owner.ServerLinesAsync()).Values["COPIA_B2_BALDE"];
        var bucket = owner.B2.Buckets.Should().ContainSingle(bucket => bucket.Name == name).Subject;
        bucket.Retention.Should().Be(new B2Retention("compliance", 14, "days"));
        bucket.Rules.Should().ContainSingle();
        var copy = BackupFile.From(0.5);
        owner.B2.AddFile(bucket, copy.Name, copy.Content, copy.At);
        (await owner.FetchAsync()).ShouldSucceed();
        (await owner.CopiesHereAsync()).Should().ContainKey(copy.Name);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Balde_que_o_B2_responde_sem_a_trava_nao_vale_como_pronto()
    {
        // Dado um B2 que aceita a trava e não a guarda
        await using var owner = await BackupOwner.StartAsync(computer);
        owner.B2.ForgetsTheLock = true;

        var install = await owner.InstallAsync();

        // Então a pessoa fica sabendo, e nenhuma chave vai para o servidor
        install.ShouldFail();
        install.Screen.Should().MatchRegex("(?i)trava");
        owner.B2.Keys.Should().BeEmpty();
        (await owner.LinesAsync($"grep -rl '^COPIA_B2_CHAVE=.' {owner.Home} || true")).Should().BeEmpty();

        // E quando ele guarda, termina
        owner.B2.ForgetsTheLock = false;
        (await owner.InstallAsync()).ShouldSucceed();
        owner.Bucket().Retention.Should().Be(new B2Retention("compliance", 14, "days"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Variavel_que_a_pessoa_ja_exportava_nao_leva_segredo_ao_ambiente_dos_programas()
    {
        // Dadas, já exportadas, variáveis com o nome de todas as que o programa usa
        await using var owner = await BackupOwner.StartAsync(computer);
        var program = await File.ReadAllTextAsync(RepositoryPaths.Combine("deploy", "servidor", "buscar-copias.sh"), TestContext.Current.CancellationToken);
        owner.Exported = Variable().Matches(program).Select(match => match.Groups["name"].Value).Distinct(StringComparer.Ordinal)
            .ToDictionary(name => name, _ => "de-quem-chama", StringComparer.Ordinal);
        owner.Exported.Should().NotBeEmpty();

        // Quando ela instala, busca e abre, então tudo funciona. O BackupOwner confere o ambiente de cada programa chamado
        (await owner.InstallAsync()).ShouldSucceed();
        var copy = BackupFile.From(0.5, await owner.EncryptAsync("dados"u8.ToArray()));
        owner.Send(copy);
        (await owner.FetchAsync()).ShouldSucceed();
        (await owner.RunAsync(["abrir", $"{owner.Copies}/{copy.Name}", "aberta.dump"], owner.Answers())).ShouldSucceed();
        (await owner.ReadAsync($"{owner.Home}/aberta.dump")).Should().Equal("dados"u8.ToArray());
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Instalar_de_novo_diz_que_ja_esta_e_nao_troca_nada()
    {
        await using var owner = await BackupOwner.InstalledAsync(computer, keepsClock: true);
        var (buckets, keys, files) = (owner.B2.Buckets, owner.B2.Keys, await owner.SnapshotAsync());

        // Quando roda de novo, então nem pergunta
        var again = await owner.RunAsync(["instalar"]);

        again.Screen.Should().MatchRegex("(?i)já");
        owner.B2.Buckets.Should().Equal(buckets);
        owner.B2.Keys.Should().Equal(keys);
        (await owner.SnapshotAsync()).Should().Equal(files);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Computador_novo_com_a_segunda_via_usa_o_mesmo_balde_troca_as_duas_chaves_e_abre_uma_copia_antiga()
    {
        // Dados o computador que se perdeu, uma cópia que só ele abria, e outro balde na mesma conta, com a chave dele
        await using var lost = await BackupOwner.InstalledAsync(computer);
        var (bucket, oldKeys) = (lost.Bucket(), lost.B2.Keys);
        var dump = RandomNumberGenerator.GetBytes(300_000);
        var copy = BackupFile.From(5, await lost.EncryptAsync(dump));
        lost.Send(copy);
        var newest = BackupFile.From(0.5);
        lost.Send(newest);
        var photos = lost.B2.AddKey(lost.B2.AddBucket("fotos-da-familia"), "readFiles");

        // Quando a pessoa tira a segunda via do cofre e instala no novo
        await using var owner = await BackupOwner.OnNewComputerAsync(lost);
        var secondCopy = $"{owner.Home}/Downloads/segunda via.age";
        await owner.PutAsync(secondCopy, await lost.ReadAsync(await lost.IdentityAsync()), "644");
        (await owner.InstallAsync(secondCopy)).ShouldSucceed();

        // Então o balde é o mesmo, com as mesmas regras, e as chaves antigas do B2 não entram mais
        owner.B2.Buckets.Should().HaveCount(2);
        owner.B2.Buckets.Should().ContainSingle(each => each.Id == bucket.Id).Which.Should().BeEquivalentTo(bucket, options => options.Excluding(each => each.Revision));
        owner.B2.Keys.Should().HaveCount(3).And.Contain(photos, "a chave das fotos não é das cópias").And.NotContain(oldKeys);

        // E o servidor ganha a chave nova do B2, com a mesma chave pública
        var (_, before) = await lost.ServerLinesAsync();
        var (_, after) = await owner.ServerLinesAsync();
        after["COPIA_CHAVE_PUBLICA"].Should().Be(before["COPIA_CHAVE_PUBLICA"]);
        after["COPIA_B2_BALDE"].Should().Be(bucket.Name);
        owner.B2.Keys.Should().ContainSingle(key => key.Can("writeFiles")).Which.Id.Should().Be(after["COPIA_B2_CHAVE_ID"]);

        // E as cópias vêm e abrem aqui, sem a segunda via no lugar
        await owner.ShellAsync($"rm '{secondCopy}'");
        (await owner.FetchAsync()).ShouldSucceed();
        (await owner.CopiesHereAsync()).Keys.Should().BeEquivalentTo(copy.Name, newest.Name);
        (await owner.RunAsync(["abrir", $"{owner.Copies}/{copy.Name}", $"{owner.Home}/aberta.dump"], owner.Answers())).ShouldSucceed();
        (await owner.ReadAsync($"{owner.Home}/aberta.dump")).Should().Equal(dump);
    }

    [Theory]
    [InlineData("a senha errada")]
    [InlineData("um arquivo que não é a chave")]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Segunda_via_que_nao_abre_e_recusada_antes_de_trocar_qualquer_chave(string what)
    {
        await using var lost = await BackupOwner.InstalledAsync(computer);
        var (buckets, keys) = (lost.B2.Buckets, lost.B2.Keys);
        await using var owner = await BackupOwner.OnNewComputerAsync(lost);
        var secondCopy = $"{owner.Home}/segunda-via";
        var isWrongFile = what.Contains("arquivo", StringComparison.Ordinal);
        await owner.PutAsync(secondCopy, isWrongFile ? "uma lista de compras\n"u8.ToArray() : await lost.ReadAsync(await lost.IdentityAsync()));

        var install = await owner.RunAsync(["instalar", secondCopy], owner.Answers(password: isWrongFile ? null : WrongPassword));

        // Então quem ainda funciona continua funcionando
        install.ShouldFail();
        owner.B2.Buckets.Should().Equal(buckets);
        owner.B2.Keys.Should().Equal(keys);
    }

    [Theory]
    [InlineData]
    [InlineData("apagar")]
    [InlineData("buscar", "tudo")]
    [InlineData("abrir", "so-a-copia")]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Comando_que_nao_existe_mostra_o_uso_e_nao_faz_nada(params string[] arguments)
    {
        await using var owner = await BackupOwner.StartAsync(computer);

        var result = await owner.RunAsync(arguments);

        result.ShouldFail();
        result.Screen.Should().ContainAll("instalar", "buscar", "abrir");
        owner.B2.Calls.Should().BeEmpty();
    }

    [GeneratedRegex(@"\$\{?(?<name>[a-z_][a-z0-9_]*)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Variable();

    // A tela pode mostrar a pasta pessoal inteira ou com o til.
    private static string InHome(string text, BackupOwner owner) => text.Replace(owner.Home, "~", StringComparison.Ordinal);
}
