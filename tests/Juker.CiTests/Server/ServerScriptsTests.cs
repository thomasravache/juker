using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>Os scripts de <c>deploy/servidor/</c>, lidos do repositório.</summary>
[Trait("Category", "Unit")]
[UnsupportedOSPlatform("windows")]
public sealed class ServerScriptsTests
{
    private static readonly string[] Dangerous = ["down -v", "--volumes", "volume rm", "image rm", "prune"];

    // Os dois que mexem num servidor em uso também não apagam conta nem pasta: isso é feito com a pessoa, item por item.
    private static readonly string[] DangerousInUse = [.. Dangerous, "userdel", "rm -rf"];

    [Theory]
    [InlineData("publicar.sh")]
    [InlineData("copia-diaria.sh")]
    [Trait("Spec", "SPEC-0006:UT-03")]
    public Task Script_do_servidor_e_executavel_valido_e_nao_apaga_volume_nem_imagem(string name) => ShouldBeSafeAsync(name, Dangerous);

    [Theory]
    [InlineData("preparar-servidor.sh")]
    [InlineData("conferir-servidor.sh")]
    [Trait("Spec", "SPEC-0059:UT-03")]
    public Task Script_que_prepara_ou_confere_e_executavel_valido_e_nao_apaga_nada_do_servidor(string name) =>
        ShouldBeSafeAsync(name, DangerousInUse);

    [Theory]
    [InlineData("buscar-copias.sh")]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public Task Script_que_busca_as_copias_e_executavel_valido_e_nao_apaga_volume_nem_imagem(string name) => ShouldBeSafeAsync(name, Dangerous);

    // Os outros testes instalam uma cópia com outros valores: só este vê os de verdade.
    [Theory]
    [InlineData("B2", "https://api.backblazeb2.com")]
    [InlineData("ESPERA_RESPOSTA", "60")]
    [InlineData("ESPERA_PARADA", "60")]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Busca_das_copias_fala_com_o_B2_de_verdade_e_espera_60_segundos(string name, string value)
    {
        var script = await File.ReadAllLinesAsync(RepositoryPaths.Combine("deploy", "servidor", "buscar-copias.sh"), TestContext.Current.CancellationToken);

        script.Where(line => line.TrimStart().StartsWith($"{name}=", StringComparison.Ordinal) || line.Contains($" {name}=", StringComparison.Ordinal))
            .Should().Equal([$"{name}={value}"], "ela é dada uma vez só");
    }

    // O publicar-app.sh troca os arquivos do app e tira as imagens antigas dele: só os dados estão fora do alcance.
    [Theory]
    [InlineData("porteiro.sh")]
    [InlineData("publicar-app.sh")]
    [Trait("Spec", "SPEC-0060:UT-03")]
    public Task Script_que_publica_e_executavel_valido_e_nao_apaga_dado_nenhum(string name) =>
        ShouldBeSafeAsync(name, ["down -v", "--volumes", "volume rm", "prune", "userdel"]);

    private static async Task ShouldBeSafeAsync(string name, string[] forbidden)
    {
        var script = RepositoryPaths.Combine("deploy", "servidor", name);
        File.Exists(script).Should().BeTrue("o {0} vai no repositório", name);

        File.GetUnixFileMode(script).Should().HaveFlag(UnixFileMode.UserExecute, "o {0} é chamado pelo próprio arquivo", name);
        var syntax = await ProcessRunner.RunAsync("bash", ["-n", script], TestContext.Current.CancellationToken);
        syntax.ExitCode.Should().Be(0, "o {0} precisa ser Bash válido: {1}", name, syntax.Output);
        (await File.ReadAllTextAsync(script, TestContext.Current.CancellationToken)).Should().NotContainAny(forbidden);
    }
}
