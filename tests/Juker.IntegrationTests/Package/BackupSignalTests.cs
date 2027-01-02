using System.Runtime.Versioning;
using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.IntegrationTests.Package.Backblaze;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O que o serviço de sinal e quem olha este computador ficam sabendo da busca.</summary>
[Trait("Category", "Integration")]
[Collection(PersonComputerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class BackupSignalTests(SharedPersonComputer computer)
{
    [Fact]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Cada_passo_que_falha_manda_so_o_nome_dele_e_depois_vem_o_sinal_bom()
    {
        // Toda chamada do BackupOwner confere, além disto, que nenhum segredo está na tela nem nos argumentos dos programas
        await using var owner = await BackupOwner.InstalledAsync(computer);

        // velha: tudo certo, mas a cópia nova não chega
        owner.Send(BackupFile.From(4));
        await owner.FetchAsync();

        // busca: com uma de ontem aqui, o B2 recusa a chave
        await owner.PutCopyAsync(BackupFile.From(1));
        owner.B2.Fail(FakeBackblaze.AuthorizeOperation, 401, "unauthorized");
        await owner.FetchAsync();
        owner.B2.Recover();

        // recusada: chegou uma com os bytes trocados
        var copy = BackupFile.From(0.5);
        var forged = owner.B2.AddFile(owner.Bucket(), copy.Name, RandomNumberGenerator.GetBytes(1000), copy.At);
        await owner.FetchAsync();

        // E o sinal bom
        owner.B2.Empty();
        owner.Send(copy);
        (await owner.FetchAsync()).ShouldSucceed();

        owner.SearchPings.Should().Equal(("fail", "velha"), ("fail", "busca"), ("fail", "recusada"), ("", ""));

        // Então o serviço não sabe de que bar, servidor, balde ou arquivo se trata, nem quem é a pessoa
        string[] unknown =
        [
            owner.User, owner.Home, owner.Bucket().Name, owner.Bucket().Id, copy.Name, copy.Hash, forged.Id, "computador", "juker",
            .. owner.B2.Keys.Select(key => key.Id),
        ];
        owner.Signals.Pings.Should().HaveCount(4, "nada vai para outro endereço").And.OnlyContain(
            ping => unknown.All(each => !ping.Everything.Contains(each, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Sinal_que_nao_chega_nao_mostra_o_endereco_nem_perde_a_copia()
    {
        await using var owner = await BackupOwner.InstalledAsync(computer);
        var copy = BackupFile.From(0.5);
        owner.Send(copy);
        owner.Signals.Status = 500;

        var result = await owner.FetchAsync();

        result.Screen.Should().NotContain(new Uri(owner.Signals.AddressFromContainer(owner.SearchCheck)).Authority);
        result.Screen.Should().NotMatchRegex("(?i)não existe", "o serviço só está fora do ar");
        (await owner.CopiesHereAsync()).Should().ContainKey(copy.Name);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Endereco_de_sinal_que_ja_nao_existe_e_dito_na_tela_mesmo_com_a_resposta_200()
    {
        // Dada a verificação da busca apagada no site
        await using var owner = await BackupOwner.InstalledAsync(computer);
        var copy = BackupFile.From(0.5);
        owner.Send(copy);
        owner.Signals.DeleteCheck(owner.SearchCheck);

        // Quando a busca dá certo, então a cópia vem, mas ninguém vai saber das próximas falhas: a pessoa precisa consertar
        var result = await owner.FetchAsync();
        owner.Signals.Lost.Should().ContainSingle(ping => ping.IsGood && ping.Check == owner.SearchCheck);
        await owner.ShouldHaveAsync(copy);
        result.ShouldFail();
        result.Screen.Should().MatchRegex("(?i)(sinal|endereço).*não existe|não existe.*(sinal|endereço)");

        // E com uma falha, também
        owner.B2.Fail(FakeBackblaze.AuthorizeOperation, 401, "unauthorized");
        result = await owner.FetchAsync();
        owner.Signals.Lost.Should().HaveCount(2).And.Subject.Last().Body.Should().Be("busca");
        result.ShouldFail();
        result.Screen.Should().MatchRegex("(?i)(sinal|endereço).*não existe|não existe.*(sinal|endereço)");
    }
}
