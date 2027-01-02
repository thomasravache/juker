using System.Runtime.Versioning;
using System.Security.Cryptography;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>buscar-copias.sh abrir</c>, com uma cópia cifrada pelo <c>age</c> de verdade, só com a chave pública, como no servidor.</summary>
[Trait("Category", "Integration")]
[Collection(PersonComputerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class OpenBackupTests(SharedPersonComputer computer)
{
    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Abrir_devolve_os_bytes_com_a_senha_certa_e_recusa_a_errada_o_destino_que_existe_e_a_copia_estragada()
    {
        // Dada uma cópia que veio do B2
        await using var owner = await BackupOwner.InstalledAsync(computer);
        var dump = RandomNumberGenerator.GetBytes(300_000);
        var copy = BackupFile.From(0.5, await owner.EncryptAsync(dump));
        owner.Send(copy);
        (await owner.FetchAsync()).ShouldSucceed();
        var file = $"{owner.Copies}/{copy.Name}";

        // Com a senha errada, nada é criado
        var before = await owner.SnapshotAsync();
        var wrong = await owner.RunAsync(["abrir", file, "aberta.dump"], owner.Answers(password: "outra senha qualquer"));
        wrong.ShouldFail();
        wrong.Screen.Should().MatchRegex("(?i)senha");
        (await owner.SnapshotAsync()).Should().Equal(before);

        // Com a certa, são os bytes de antes, só para a pessoa, na pasta em que ela está
        (await owner.RunAsync(["abrir", file, "aberta.dump"], owner.Answers())).ShouldSucceed();
        (await owner.ReadAsync($"{owner.Home}/aberta.dump")).Should().Equal(dump);
        (await owner.ShellAsync("stat -c %a ~/aberta.dump")).Should().Be("600");

        // O destino que já existe não é trocado, mesmo que seja um atalho para lugar nenhum
        await owner.ShellAsync("echo outra coisa > ocupado.dump && ln -s ~/fora.dump atalho.dump");
        before = await owner.SnapshotAsync();
        foreach (var taken in (string[])["ocupado.dump", "atalho.dump"])
        {
            (await owner.RunAsync(["abrir", file, taken], owner.Answers())).ShouldFail();
            (await owner.SnapshotAsync()).Should().Equal(before);
        }

        // E a cópia cortada não deixa meio banco no lugar
        await owner.ShellAsync($"head -c 200000 {file} > cortada.age");
        before = await owner.SnapshotAsync();
        (await owner.RunAsync(["abrir", "cortada.age", "metade.dump"], owner.Answers())).ShouldFail();
        (await owner.SnapshotAsync()).Should().Equal(before);
    }
}
