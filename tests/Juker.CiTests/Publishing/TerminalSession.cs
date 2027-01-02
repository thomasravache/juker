using System.Text.Json;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>O que aconteceu num terminal de verdade, aberto por <c>Computer/terminal.py</c>.</summary>
/// <param name="ExitCode">Com que código o comando saiu.</param>
/// <param name="Screen">Tudo o que apareceu, com os caracteres de controle.</param>
/// <param name="Replies">Cada resposta, na ordem, com o que já estava na tela quando ela foi digitada.</param>
internal sealed record TerminalSession(int ExitCode, string Screen, IReadOnlyList<(Reply Reply, string Screen)> Replies)
{
    private const string Driver = "terminal.py";

    /// <summary>A pessoa chegou a responder a esta pergunta?</summary>
    public bool Asked(string question) => Replies.Any(reply => string.Equals(reply.Reply.When, question, StringComparison.Ordinal));

    /// <summary>O que ela já tinha lido quando digitou a senha.</summary>
    public string BeforePassword()
    {
        Asked(Questions.Password).Should().BeTrue("o publicar chega a pedir a senha. Tela:\n{0}", Screen);
        return Replies.First(reply => string.Equals(reply.Reply.When, Questions.Password, StringComparison.Ordinal)).Screen;
    }

    /// <summary>As últimas cinco linhas com texto: onde fica o motivo de ele ter parado.</summary>
    public string LastLines() => string.Join('\n', Screen.Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)).TakeLast(5));

    public static async Task<TerminalSession> RunAsync(
        IReadOnlyList<string> command, string folder, IReadOnlyDictionary<string, string> environment, IReadOnlyList<Reply> replies, int seconds = 60)
    {
        var request = JsonSerializer.Serialize(new
        {
            comando = command,
            ambiente = environment,
            pasta = folder,
            limite = seconds,
            regras = replies.Select(reply => new { quando = reply.When, envia = reply.Send, vezes = reply.Times, antes = reply.Before }),
        });
        var script = RepositoryPaths.Combine("tests", "Juker.CiTests", "Publishing", "Computer", Driver);
        var result = await ProcessRunner.RunAsync("/usr/bin/python3", ["-I", script], TestContext.Current.CancellationToken, input: request);
        result.ExitCode.Should().Be(0, "o terminal do teste precisa funcionar: {0}", result.Output);

        using var answer = JsonDocument.Parse(result.StandardOutput);
        var root = answer.RootElement;
        var screen = root.GetProperty("tela").GetString()!;
        root.GetProperty("sem_resposta").GetString().Should().BeNull("o teste sabe responder a toda pergunta. Tela:\n{0}", screen);
        root.GetProperty("venceu").GetBoolean().Should().BeFalse("o comando termina em {0} s. Tela:\n{1}", seconds, screen);

        // O Python conta caracteres inteiros, e o .NET conta as metades dos que estão fora do plano básico: o corte é feito por runas.
        var runes = screen.EnumerateRunes().ToList();
        return new TerminalSession(
            root.GetProperty("saida").GetInt32(),
            screen,
            [.. root.GetProperty("respostas").EnumerateArray().Select(each => (
                replies[each.GetProperty("regra").GetInt32()],
                string.Concat(runes.Take(each.GetProperty("em").GetInt32()))))]);
    }
}
