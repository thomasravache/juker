using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// A publicação de ponta a ponta: o <c>publicar</c> de verdade assina no computador da pessoa, com a senha digitada num terminal, e a
/// resposta é a do servidor, que a dá pelo SSH e pelo porteiro. De mentira é só o GitHub: a CI, o atestado e quem roda o
/// <c>publicar.yml</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PublishServerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class PublishJourneyTests(SharedPublishServer shared)
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string First = SharedPublishServer.First;

    // As perguntas do publicar, pelo mínimo que cada uma precisa dizer. São as mesmas de Questions.cs, em Juker.CiTests.
    private const string Password = "(?i)senha|passphrase";

    private static readonly (string When, string Answer)[] Usual =
    [
        (@"(?i)^\W*conta\b", "dona"),
        (@"(?i)^\W*reposit[óo]rio\b", "bar/juker"),
        (@"(?i)v\d+\.\d+\.\d+.*\benter\b|\benter\b.*v\d+\.\d+\.\d+", ""),
    ];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private PublishServer Server => shared.Server;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-01")]
    public async Task Versao_assinada_com_a_senha_no_computador_da_pessoa_entra_no_ar_e_so_ela_muda()
    {
        // Dado a v1.0.0 no ar, com uma linha gravada, e o publicar no computador da pessoa, com a segunda via da chave
        await shared.OnAirAsync(TestContext.Current.CancellationToken);
        File.Exists(RepositoryPaths.Combine(".github", "workflows", "publicar.yml")).Should().BeTrue("é ele que o publicar chama");
        await shared.SqlAsync("drop table if exists prova; create table prova (texto text); insert into prova values ('de antes')", Cancellation);
        var password = $"frase {RandomNumberGenerator.GetHexString(12, lowercase: true)}";
        await Server.ShellAsync($"montar_computador '{password}'", Cancellation);
        await ShouldRunAsync(["criar-chave", "/computador/segunda-via"], password);

        // E uma imagem velha, que ficou no servidor, e uma mudança pronta na main, que traz até arquivos com o nome dos que são dele
        await Server.ShellAsync(
            """
            docker pull -q "$(imagem v0.9.0)"
            mudanca_pronta v1.1.0 '
              echo intruso > .env; echo intruso > servidor/assinantes; echo intruso > servidor/app.conf
              echo "echo intruso" >> servidor/porteiro.sh; echo "echo intruso" >> servidor/publicar-app.sh'
            """,
            Cancellation);
        var untouched = await shared.UntouchedAsync(Cancellation);

        // Quando a pessoa publica, aceitando o número e digitando a senha
        var screen = await ShouldRunAsync(["juker"], password);

        // Então a tela mostra a resposta do servidor, e a v1.1.0 responde, com o site.caddy dela na entrada
        screen.Split('\n').Should().Contain(line => line.Trim() == "Versão v1.1.0 no ar.", "a frase é a do servidor. Tela:\n{0}", screen);
        await shared.ShouldBeOnAirAsync("v1.1.0", Cancellation);
        await shared.ShouldAnswerAsync("situacao", 0, $"No ar: v1.1.0. Anterior: {First}.", Cancellation);

        // E a linha continua lá, e o que é do servidor tem os mesmos bytes: a publicação não troca o porteiro, quem assina nem o .env
        (await shared.SqlAsync("select texto from prova", Cancellation)).Should().Be("de antes");
        (await shared.UntouchedAsync(Cancellation)).Should().Equal(untouched);

        // E só ficam as imagens das duas
        (await Server.LinesAsync("imagens", Cancellation)).Should().BeEquivalentTo(await shared.ImagesOfAsync(Cancellation, First, "v1.1.0"));

        // E, daí em diante, o preparar-servidor.sh de um clone é recusado, diz qual usar e não muda nada
        var before = await Server.LinesAsync("retrato", Cancellation);
        var clone = await Server.RunAsync("/codigo/deploy/servidor/preparar-servidor.sh", Cancellation, PublisherAnswers.All);
        clone.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", clone.Screen);
        clone.Screen.Should().Contain("/srv/apps/juker/servidor/preparar-servidor.sh");
        (await Server.LinesAsync("retrato", Cancellation)).Should().Equal(before);
    }

    // Roda o publicar instalado num terminal de verdade, com a conta da pessoa, e devolve a tela. Ele precisa pedir a senha e sair com 0.
    private async Task<string> ShouldRunAsync(string[] arguments, string password)
    {
        var request = JsonSerializer.Serialize(new
        {
            comando = (string[])["/computador/instalado/publicar", .. arguments],
            ambiente = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["HOME"] = "/computador/casa",
                ["PATH"] = "/usr/local/bin:/usr/bin:/bin",
                ["TERM"] = "xterm-256color",
                ["LANG"] = "C.UTF-8",
                ["USER"] = "dona",
                ["SHELL"] = "/bin/bash",
            },
            pasta = "/computador/casa",
            limite = 180,
            regras = Usual.Prepend((When: Password, Answer: password)).Select(rule => new { quando = rule.When, envia = $"{rule.Answer}\n", vezes = 1 }),
        });
        var terminal = await Server.RunAsync("runuser -u dona -- python3 -I /computador/terminal.py", Cancellation, request);
        terminal.ExitCode.Should().Be(0, "o terminal do teste precisa funcionar:\n{0}", terminal.Screen);

        using var answer = JsonDocument.Parse(terminal.Output);
        var root = answer.RootElement;
        var screen = root.GetProperty("tela").GetString()!;
        var unknown = await Server.RunAsync("cat /computador/desconhecidos.jsonl", Cancellation);
        unknown.Output.Should().BeEmpty("o gh falso precisa aprender isso, em Juker.CiTests/Publishing/FakeGitHub/gh");
        root.GetProperty("sem_resposta").GetString().Should().BeNull("o teste sabe responder a toda pergunta. Tela:\n{0}", screen);
        root.GetProperty("venceu").GetBoolean().Should().BeFalse("o comando termina a tempo. Tela:\n{0}", screen);
        root.GetProperty("saida").GetInt32().Should().Be(0, "a tela mostrou:\n{0}\nNo servidor:\n{1}", screen, await shared.LogAsync(Cancellation));
        root.GetProperty("respostas").EnumerateArray().Should().Contain(
            each => each.GetProperty("regra").GetInt32() == 0, "sem a senha de quem assina, nada é assinado. Tela:\n{0}", screen);
        return screen;
    }
}
