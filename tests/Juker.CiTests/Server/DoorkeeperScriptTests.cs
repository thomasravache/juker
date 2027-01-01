using System.Runtime.Versioning;
using System.Text;
using AwesomeAssertions;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>
/// O <c>porteiro</c>, que é tudo o que a chave guardada no GitHub alcança: três pedidos passam, e o resto não chega a lugar nenhum.
/// </summary>
[Trait("Category", "Unit")]
[UnsupportedOSPlatform("windows")]
public sealed class DoorkeeperScriptTests : IClassFixture<DoorkeeperScriptTests.Door>
{
    private const string Program = "/usr/local/sbin/publicar-app";

    // Tenta deixar um arquivo no servidor. Se o arquivo aparecer, algo do pedido foi executado.
    private const string Intrusion = "touch /tmp/invadido";

    private static readonly string[] Right = ["publicar v1.2.3", "publicar v0.0.1", "publicar v10.20.30", "voltar", "situacao"];

    private static readonly Dictionary<string, byte[]?> Wrong = new(StringComparer.Ordinal)
    {
        ["sem pedido nenhum, que abriria uma shell"] = null,
        ["vazio"] = [],
        ["outro comando depois"] = Text($"publicar v1.0.0; {Intrusion}"),
        ["outro comando se der certo"] = Text($"situacao && {Intrusion}"),
        ["outro comando numa tubulação"] = Text($"situacao | {Intrusion}"),
        ["comando dentro da versão"] = Text($"publicar $({Intrusion})"),
        ["comando entre crases"] = Text($"publicar `{Intrusion}`"),
        ["comando depois de uma versão certa"] = Text($"publicar v1.0.0$({Intrusion})"),
        ["comando numa conta"] = Text($"publicar v1.0.a[$({Intrusion})]"),
        ["comando na segunda linha"] = Text($"publicar v1.0.0\n{Intrusion}"),
        ["pedido certo na segunda linha"] = Text($"{Intrusion}\npublicar v1.0.0"),
        ["quebra de linha no fim"] = Text("publicar v1.0.0\n"),
        ["quebra de linha no começo"] = Text("\nsituacao"),
        ["fim de linha do Windows"] = Text("situacao\r"),
        ["versão com dois números"] = Text("publicar v1.0"),
        ["versão com quatro números"] = Text("publicar v1.2.3.4"),
        ["versão com zero na frente"] = Text("publicar v01.0.0"),
        ["versão com zero na frente no fim"] = Text("publicar v1.0.00"),
        ["versão sem a letra"] = Text("publicar 1.0.0"),
        ["versão com letra maiúscula"] = Text("publicar V1.0.0"),
        ["versão de teste"] = Text("publicar v1.0.0-rc.1"),
        ["versão com pontos trocados"] = Text("publicar v1a0b0"),
        ["versão com asterisco"] = Text("publicar v1.0.*"),
        ["versão que é uma pasta"] = Text("publicar v1.0.0/../../x"),
        ["sem a versão"] = Text("publicar"),
        ["sem a versão, com espaço"] = Text("publicar "),
        ["opção no lugar da versão"] = Text("publicar --help"),
        ["palavra a mais"] = Text("publicar v1.0.0 agora"),
        ["palavra a mais na volta"] = Text("voltar v1.0.0"),
        ["palavra a mais na situação"] = Text("situacao outro"),
        ["espaço no começo"] = Text(" publicar v1.0.0"),
        ["espaço no fim"] = Text("situacao "),
        ["dois espaços"] = Text("publicar  v1.0.0"),
        ["tabulação"] = Text("publicar\tv1.0.0"),
        ["espaço que não quebra"] = Text("publicar\u00A0v1.0.0"),
        ["maiúsculas"] = Text("Situacao"),
        ["com acento"] = Text("situação"),
        ["algarismos largos"] = Text("publicar v１.２.３"),
        ["algarismos árabes"] = Text("publicar v١.٢.٣"),
        ["fração no lugar do número"] = Text("publicar v½.0.0"),
        ["bytes que não são texto"] = [.. Text("publicar v1.0.0"), 0xFF, 0xFE],
        ["entre aspas"] = Text("\"situacao\""),
        ["com o nome do app"] = Text("juker situacao"),
        ["o programa de dentro"] = Text($"{Program} juker situacao"),
        ["uma shell"] = Text("bash -i"),
        ["cópia de arquivos"] = Text("scp -t /tmp"),
        ["sftp"] = Text("internal-sftp"),
        ["sftp pelo programa"] = Text("/usr/lib/openssh/sftp-server"),
        ["muito comprido"] = Text(new string('a', 50_000)),
        ["certo no começo e muito comprido"] = Text("publicar v1.0.0" + new string(' ', 50_000)),
    };

    private static readonly (string Sentence, int ExitCode)[] Replies =
    [
        ("Versão v1.2.0 no ar.", 0),
        ("Essa versão não existe.", 1),
        ("A versão v1.2.0 não ficou pronta. Continua no ar a v1.1.0.", 3),
        ("Nenhuma versão ficou pronta. Entre no servidor.", 4),
    ];

    private readonly Door _door;

    public DoorkeeperScriptTests(Door door)
    {
        _door = door;
    }

    public static TheoryData<string> RightRequests() => [.. Right];

    public static TheoryData<string> WrongRequests() => [.. Wrong.Keys];

    public static TheoryData<int> ReplyNumbers() => [.. Enumerable.Range(0, Replies.Length)];

    [Theory]
    [MemberData(nameof(RightRequests))]
    [Trait("Spec", "SPEC-0060:UT-03")]
    public async Task Pedido_certo_chega_ao_publicar_app_com_o_nome_do_app_da_chave(string request)
    {
        var run = await _door.ToAsync(request);

        run.Calls.Should().ContainSingle().Which.Should().Equal([Program, "juker", .. request.Split(' ')]);
        run.ExitCode.Should().Be(0);
        run.Error.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(WrongRequests))]
    [Trait("Spec", "SPEC-0060:UT-03")]
    public async Task Pedido_torto_e_recusado_sem_executar_nada(string what)
    {
        var run = await _door.ToAsync(what);

        run.Output.TrimEnd('\n').Should().Be("Pedido recusado.", "o pedido é: {0}", what);
        run.Error.Should().BeEmpty();
        run.ExitCode.Should().Be(1);
        run.Calls.Should().BeEmpty("o sudo nem é chamado");
        run.Invaded.Should().BeFalse("nada do pedido é executado");
    }

    [Theory]
    [MemberData(nameof(ReplyNumbers))]
    [Trait("Spec", "SPEC-0060:UT-03")]
    public async Task Frase_e_codigo_do_publicar_app_chegam_e_o_erro_dele_nao(int number)
    {
        var (sentence, exitCode) = Replies[number];

        var run = await _door.ToAsync(sentence);

        run.Output.TrimEnd('\n').Should().Be(sentence);
        run.ExitCode.Should().Be(exitCode);
        run.Error.Should().BeEmpty("o registro do GitHub é público, e o detalhe fica no servidor");
    }

    private static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>Todos os pedidos, feitos de uma vez no primeiro teste, para a falha sair como asserção.</summary>
    public sealed class Door
    {
        private Task<Dictionary<string, DoorkeeperRun>>? _runs;

        internal async Task<DoorkeeperRun> ToAsync(string name) => (await (_runs ??= AskAllAsync()))[name];

        private static async Task<Dictionary<string, DoorkeeperRun>> AskAllAsync()
        {
            var requests = new List<KeyValuePair<string, DoorkeeperRequest>>();
            requests.AddRange(Right.Select(request => KeyValuePair.Create(request, DoorkeeperRequest.Of(request))));
            requests.AddRange(Wrong.Select(wrong => KeyValuePair.Create(wrong.Key, new DoorkeeperRequest(wrong.Value))));
            requests.AddRange(Replies.Select(reply => KeyValuePair.Create(
                reply.Sentence,
                DoorkeeperRequest.Of("publicar v1.2.0") with
                {
                    Reply = reply.Sentence + "\n",
                    ReplyCode = reply.ExitCode,
                    Noise = "sudo: unable to resolve host servidor\n/srv/apps/juker/.env: segredo\n",
                })));

            var runs = await DoorkeeperRun.AskAsync([.. requests.Select(request => request.Value)], CancellationToken.None);
            return requests.Select(request => request.Key).Zip(runs).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
        }
    }
}
