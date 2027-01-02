using AwesomeAssertions;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>
/// SPEC-0060:UT-02 — o que a pessoa lê antes de digitar a senha é tudo o que entra, e o número sugerido é o certo (AB-08 e AB-09).
/// </summary>
[Trait("Category", "Unit")]
public sealed class WhatGoesInTests
{
    private const string OldMigration = "src/Modules/Queue/Juker.Modules.Queue/Infrastructure/Persistence/Migrations/20260101000000_Primeira.cs";
    private const string NewMigration = "src/Modules/Novo/Juker.Modules.Novo/Infrastructure/Persistence/Migrations/20270101000000_Segunda.cs";

    // Cada código vem logo antes da palavra "marca": se a tela tiver os dois juntos, ele passou.
    private static readonly string[] Codes =
        ["\e[2K", "\e[1A", "\e]0;", "\a", "\b", "\r", "\u009b2K", "\u202e", "\u2066", "\u200f", "\u2028", "\u0085"];

    // Os que o git aceita no nome de uma etiqueta.
    private static readonly string[] CodesInNames = ["\u009b2K", "\u202e", "\u2066", "\u200f", "\u2028", "\u0085"];

    /// <summary>O que entrou na <c>main</c> depois da <c>v1.0.0</c>, e o número que isso pede.</summary>
    private static readonly Dictionary<string, (string[] Titles, string Number)> Numbers = new(StringComparer.Ordinal)
    {
        ["correção"] = (["fix: conta certa"], "v1.0.1"),
        ["só documentação"] = (["docs: guia"], "v1.0.1"),
        ["título sem tipo"] = (["Arruma a tela"], "v1.0.1"),
        ["novidade"] = (["feat: cardápio"], "v1.1.0"),
        ["novidade com escopo"] = (["feat(fila): ordem"], "v1.1.0"),
        ["quebra"] = (["feat!: outra entrada"], "v2.0.0"),
        ["quebra com escopo, numa correção"] = (["fix(api)!: outro endereço"], "v2.0.0"),
        ["quebra dita no fim da mensagem"] = (["feat: outra entrada\n\nBREAKING CHANGE: o endereço antigo saiu"], "v2.0.0"),
        ["a novidade no meio"] = (["fix: um", "feat: dois", "docs: três"], "v1.1.0"),
        ["a quebra antes de tudo"] = (["refactor!: um", "feat: dois", "fix: três"], "v2.0.0"),
        ["novidade desfeita"] = (["Revert \"feat!: outra entrada\""], "v1.0.1"),
        ["o tipo citado no meio do título"] = (["docs: quando usar feat: ou feat!: num título"], "v1.0.1"),
        ["palavra que só começa igual"] = (["feature: outra coisa"], "v1.0.1"),
    };

    /// <summary>Etiquetas de número alto, postas depois de uma mudança, que não podem escondê-la.</summary>
    public static readonly TheoryData<string> TagsThatDoNotCount =
        ["sem assinatura", "leve, sem mensagem", "assinada com outra chave", "assinada, com outro nome", "assinada e mexida depois", "assinada, fora da main"];

    /// <summary>Mudanças de <c>deploy/</c> e de <c>.github/</c> com título inocente, e o que a tela tem de dizer.</summary>
    private static readonly Dictionary<string, (string Commands, string Shown)> Hidden = new(StringComparer.Ordinal)
    {
        ["arquivo que sai de deploy"] = ("mkdir -p docs && git mv deploy/antigo.sh docs/antigo.sh", "deploy/antigo.sh"),
        ["arquivo que entra em deploy"] = ("git mv README.md deploy/leia.md", "deploy/leia.md"),
        ["arquivo que troca de nome dentro de deploy"] = ("git mv deploy/antigo.sh deploy/novo.sh", "deploy/antigo.sh"),
        ["arquivo apagado"] = ("git rm -q deploy/antigo.sh", "deploy/antigo.sh"),
        ["só a permissão"] = ("git update-index --chmod=+x deploy/antigo.sh", "deploy/antigo.sh"),
        ["arquivo que vira link"] = ("rm deploy/antigo.sh && ln -s /etc/passwd deploy/antigo.sh && git add deploy", "deploy/antigo.sh"),
        ["submódulo que pede para não aparecer"] =
            ("""
             printf '[submodule "x"]\n\tpath = deploy/modulo\n\turl = https://example.com/x\n\tignore = all\n' > .gitmodules
             git add .gitmodules && git update-index --add --cacheinfo 160000,1111111111111111111111111111111111111111,deploy/modulo
             """, "deploy/modulo"),
        ["nome que apaga a linha"] = ("printf x > $'deploy/\\e[2Kmarca.sh' && git add deploy", "marca.sh"),
        ["ação usada pelos workflows"] = ("mkdir -p .github/actions/x && echo 'name: x' > .github/actions/x/action.yml && git add .github", ".github/actions/x/action.yml"),
        ["deploy que os atributos mandam não comparar"] =
            ("echo 'deploy/** -diff binary linguist-generated' > .gitattributes && echo mudou > deploy/antigo.sh && git add .", "deploy/antigo.sh"),
    };

    public static TheoryData<string> NumberCases => [.. Numbers.Keys];

    public static TheoryData<string> HiddenCases => [.. Hidden.Keys];

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Mostra_tudo_o_que_entra_pelo_titulo_do_PR_e_separa_o_que_pede_atencao()
    {
        // Dados PRs do GitHub, um commit direto, uma etiqueta alta sem assinatura e um título com código de terminal
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        await github.MergeAsync(11, "feat: cardápio com foto", ("src/a.cs", "a"));
        await github.MergeAsync(12, "fix(fila): conta certa", (NewMigration, "// segunda"), (OldMigration, "// mexida"));
        var direct = await github.CommitAsync("docs: texto sem PR", ("deploy/compose.yaml", "services: { novo: {} }\n"));
        await github.TagAsync(key: null, "v7.0.0", direct);
        await github.MergeAsync(13, $"chore: limpeza {string.Join(' ', Codes.Select(code => $"{code}marca"))}", (FakeGitHubServer.CiFile, "name: ci\n"));
        await github.PushAsync();
        var commit = await github.HeadAsync();
        github.MakeReady(commit);
        github.WorkflowWillSay(WorkflowLog.Answer("Versão v7.1.0 no ar."));

        // Quando a pessoa publica, aceitando o número
        var session = await computer.PublishAsync();

        // Então, antes da senha, ela leu cada mudança pelo título, e não pelo nome do ramo nem pelos commits de dentro dele
        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        var read = session.BeforePassword();
        read.Should().ContainAll("feat: cardápio com foto", "fix(fila): conta certa", "docs: texto sem PR", "chore: limpeza");
        read.Should().NotContainAny("ramo-11", "ramo-12", "ramo-13", "wip:");
        read.Should().NotContain(PublishingComputer.FirstTitle, "isso já estava na v1.0.0");

        // E o que mexe no banco, em .github/ e em deploy/, arquivo por arquivo
        read.Should().ContainAll("20270101000000_Segunda", "20260101000000_Primeira", "deploy/compose.yaml", FakeGitHubServer.CiFile);
        read.Should().NotContain("src/a.cs", "só o que pede atenção sai por arquivo");

        // E nenhum código do título chegou à tela
        session.Screen.Should().NotContainAny(Codes.Select(code => $"{code}marca"));

        // E a etiqueta sem assinatura virou aviso, e o número passou dela
        read.Should().MatchRegex(@"v7\.0\.0\b");
        var (message, signed) = await computer.ReadTagAsync("v7.1.0");
        signed.Should().Be(commit);
        message.Should().Be($"juker v7.1.0\n\nimagem: {github.Image}@{FakeGitHubServer.DigestOf(commit)}");
        (await computer.IsSignedAsync("v7.1.0")).Should().BeTrue();
        github.Dispatches().Should().ContainSingle().Which.Should().BeEquivalentTo(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["acao"] = "publicar", ["versao"] = "v7.1.0" });
    }

    [Theory]
    [MemberData(nameof(NumberCases))]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Numero_segue_o_maior_tipo_entre_os_titulos(string name)
    {
        // Dados estes títulos, metade por PR e metade direto
        var (titles, number) = Numbers[name];
        await using var computer = await PublishingComputer.StartAsync();
        foreach (var (index, title) in titles.Index())
        {
            _ = index % 2 == 0 ? await computer.GitHub.MergeAsync(20 + index, title, ($"src/{index}", title)) : await computer.GitHub.CommitAsync(title);
        }

        await computer.GitHub.PushAsync();
        computer.GitHub.MakeReady(await computer.GitHub.HeadAsync());
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer($"Versão {number} no ar."));

        // Quando a pessoa aceita o número com Enter, então é este
        var session = await computer.PublishAsync();

        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        session.BeforePassword().Should().ContainAll(titles.Select(title => title.Split('\n')[0]));
        (await computer.GitHub.TagsAsync()).Should().BeEquivalentTo("v1.0.0", number);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Quebra_num_commit_direto_tambem_vale_pela_mensagem()
    {
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.GitHub.CommitAsync("fix: outra entrada\n\nTexto.\n\nBREAKING CHANGE: o endereço antigo saiu");
        await computer.GitHub.PushAsync();
        computer.GitHub.MakeReady(commit);
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v2.0.0 no ar."));

        (await computer.PublishAsync()).ExitCode.Should().Be(0);

        (await computer.GitHub.TagsAsync()).Should().Contain("v2.0.0");
    }

    [Theory]
    [MemberData(nameof(TagsThatDoNotCount))]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Etiqueta_que_nao_vale_nao_esconde_a_mudanca_vira_aviso_e_o_numero_passa_dela(string kind)
    {
        // Dada uma mudança e, depois dela, uma etiqueta de número alto que não vale
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        var commit = await github.CommitAsync("fix: mudança escondida", ("src/a.cs", "a"));
        await github.PushAsync();
        github.MakeReady(commit);
        await AddTagAsync(computer, kind, "v9.9.9", commit);
        github.WorkflowWillSay(WorkflowLog.Answer("Versão v9.9.10 no ar."));

        // Quando a pessoa publica, então a mudança aparece, a etiqueta é avisada e o número passa dela
        var session = await computer.PublishAsync();

        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        session.BeforePassword().Should().Contain("fix: mudança escondida").And.MatchRegex(@"v9\.9\.9\b");
        (await computer.ReadTagAsync("v9.9.10")).Commit.Should().Be(commit);
    }

    [Theory]
    [MemberData(nameof(TagsThatDoNotCount))]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Etiqueta_que_nao_vale_e_avisada_tambem_quando_o_numero_dela_e_menor_que_o_da_ultima(string kind)
    {
        // Dadas a v1.0.0, que vale, uma etiqueta de número menor que não vale e outra, menor ainda, que vale
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        var commit = await computer.ReleaseAsync("fix: conta certa");
        await AddTagAsync(computer, kind, "v0.9.0", commit);
        await github.TagAsync(computer.OpenKey, "v0.5.0", computer.FirstCommit);
        github.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        var session = await computer.PublishAsync();

        // Então só a que não vale é avisada, antes da senha, e nem a comparação nem o número mudam
        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        session.BeforePassword().Should().MatchRegex(@"\bv0\.9\.0\b").And.NotContain("v0.5.0").And.NotContain(PublishingComputer.FirstTitle);
        (await computer.ReadTagAsync("v1.0.1")).Commit.Should().Be(commit);
    }

    [Theory]
    [InlineData("fix: conta certa")]
    [InlineData("feat: cardápio")]
    [InlineData("feat!: outra entrada")]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Etiqueta_no_maior_numero_para_antes_do_numero_e_da_senha_e_diz_qual_apagar(string title)
    {
        // Dada uma etiqueta sem assinatura depois da qual nenhum número cabe, e outras com código de terminal no nome
        const string Highest = "v999999999.999999999.999999999";
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        var commit = await computer.ReleaseAsync(title);
        string[] disguised = [.. CodesInNames.Select(code => $"{code}marca")];
        string[] tags = [Highest, .. disguised.Select(code => $"{Highest}{code}")];
        foreach (var tag in tags)
        {
            await github.TagAsync(key: null, tag, commit);
        }

        var session = await computer.PublishAsync();

        // Então ele para com o motivo, a etiqueta e o que fazer, sem pedir o que não tem resposta certa
        session.ExitCode.Should().Be(1, "tela:\n{0}", session.Screen);
        session.Asked(Questions.Number).Should().BeFalse("nenhum número serviria. Tela:\n{0}", session.Screen);
        session.Asked(Questions.Password).Should().BeFalse();
        session.LastLines().Should().Contain(Highest).And.MatchRegex("(?i)apag").And.Contain("GitHub");
        session.Screen.Should().NotContainAny(disguised);
        await computer.ShouldHaveSentNothingAsync(["v1.0.0", .. tags]);
    }

    [Theory]
    [MemberData(nameof(HiddenCases))]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Mudanca_em_deploy_ou_em_github_sai_a_parte_mesmo_com_titulo_inocente(string name)
    {
        // Dada a mudança, num PR de título inocente
        var (commands, shown) = Hidden[name];
        await using var computer = await PublishingComputer.StartAsync();
        await computer.GitHub.RunInCloneAsync($"{commands}\ngit commit -q -m 'docs: vírgula'");
        await computer.GitHub.PushAsync();
        computer.GitHub.MakeReady(await computer.GitHub.HeadAsync());

        // Quando a pessoa chega à senha e desiste, então o arquivo estava na tela
        var session = await computer.PublishAsync(new Reply(Questions.Password, "\u0003"));

        session.BeforePassword().Should().Contain("docs: vírgula").And.Contain(shown);
        session.Screen.Should().NotContain("\e[2Kmarca");
        await computer.ShouldHaveSentNothingAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Merge_sem_PR_merge_de_merge_e_lista_comprida_aparecem_inteiros()
    {
        // Dados um merge feito à mão, um merge que trouxe outro merge, 120 commits diretos e 120 arquivos novos em deploy/
        await using var computer = await PublishingComputer.StartAsync();
        await computer.GitHub.RunInCloneAsync(
            """
            git switch -q -c dentro && git commit -q --allow-empty -m 'wip: de dentro' && git switch -q main
            git switch -q -c fora && git commit -q --allow-empty -m 'wip: de fora' && git merge -q --no-ff -m "Merge branch 'dentro' into fora" dentro
            git switch -q main && git merge -q --no-ff -m $'Merge pull request #30 from dona/fora\n\nfeat: merge de merge' fora
            git switch -q -c local && git commit -q --allow-empty -m 'wip: local' && git switch -q main
            git merge -q --no-ff -m "Merge branch 'local'" local
            for i in $(seq 1 120); do git commit -q --allow-empty -m "fix: conserto número $i."; done
            for i in $(seq 1 120); do echo "$i" > "deploy/arquivo-$i.txt"; done
            git add deploy && git commit -q -m 'chore: muitos arquivos'
            """);
        await computer.GitHub.PushAsync();
        computer.GitHub.MakeReady(await computer.GitHub.HeadAsync());

        var session = await computer.PublishAsync(new Reply(Questions.Password, "\u0003"));

        // Então cada linha da main aparece, sem paginador e sem corte, e os commits de dentro dos ramos não
        var read = session.BeforePassword();
        read.Should().ContainAll("feat: merge de merge", "Merge branch 'local'", "chore: muitos arquivos");
        read.Should().NotContain("wip:").And.NotContain("into fora");
        read.Should().ContainAll(Enumerable.Range(1, 120).Select(number => $"fix: conserto número {number}."));
        read.Should().ContainAll(Enumerable.Range(1, 120).Select(number => $"deploy/arquivo-{number}.txt"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Sem_nenhuma_versao_assinada_mostra_tudo_e_a_primeira_e_v1_0_0()
    {
        // Dado um repositório sem etiqueta
        await using var computer = await PublishingComputer.StartWithoutKeyAsync();
        await computer.InstallKeyAsync();
        var commit = await computer.ReleaseAsync("feat!: segunda mudança", ("src/a.cs", "a"));
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.0 no ar."));

        var session = await computer.PublishAsync();

        // Então a lista começa do começo, com o que já está em deploy/ e no banco, e o número é o primeiro
        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        session.BeforePassword().Should().ContainAll(PublishingComputer.FirstTitle, "feat!: segunda mudança", "deploy/compose.yaml", "20260101000000_Primeira");
        (await computer.ReadTagAsync("v1.0.0")).Commit.Should().Be(commit);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Etiqueta_que_nao_e_versao_nao_muda_o_numero_nem_derruba_o_programa()
    {
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.ReleaseAsync("fix: conta certa");
        foreach (var name in new[] { "v08.0.0", "v1.0", "v2.0.0-rc.1", "ultima", "v3.0.0.0" })
        {
            await computer.GitHub.TagAsync(key: null, name, commit);
        }

        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        var session = await computer.PublishAsync();

        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        (await computer.ReadTagAsync("v1.0.1")).Commit.Should().Be(commit);
    }

    [Theory]
    [InlineData("v3.0.0", true)]
    [InlineData("v1.0.0", false)]
    [InlineData("v0.9.0", false)]
    [InlineData("v1.10", false)]
    [InlineData("v1.0.9; id", false)]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Numero_digitado_so_vale_se_passar_do_maior_que_existe(string typed, bool accepted)
    {
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer($"Versão {typed} no ar."));

        // Se ele perguntar de novo, a pessoa desiste
        var session = await computer.PublishAsync(new Reply(Questions.Number, $"{typed}\n"), new Reply(Questions.Number, "\u0003"));

        if (accepted)
        {
            session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
            (await computer.GitHub.TagsAsync()).Should().BeEquivalentTo("v1.0.0", typed);
            return;
        }

        session.ExitCode.Should().NotBe(0);
        session.Asked(Questions.Password).Should().BeFalse("o número errado para antes da senha");
        await computer.ShouldHaveSentNothingAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Sem_nada_novo_Enter_nao_faz_nada()
    {
        await using var computer = await PublishingComputer.StartAsync();
        computer.GitHub.MakeReady(computer.FirstCommit);

        var session = await computer.PublishAsync();

        session.Asked(Questions.Again).Should().BeTrue("ele pergunta se é para pôr a mesma de novo. Tela:\n{0}", session.Screen);
        session.Asked(Questions.Password).Should().BeFalse();
        session.ExitCode.Should().Be(1, "nada foi publicado");
        await computer.ShouldHaveSentNothingAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task Sem_nada_novo_sim_assina_o_mesmo_codigo_com_o_numero_seguinte_e_a_senha()
    {
        await using var computer = await PublishingComputer.StartAsync();
        computer.GitHub.MakeReady(computer.FirstCommit);
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        var session = await computer.PublishAsync(new Reply(Questions.Again, "sim\n"));

        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        session.Asked(Questions.Password).Should().BeTrue();
        (await computer.ReadTagAsync("v1.0.1")).Commit.Should().Be(computer.FirstCommit);
        (await computer.IsSignedAsync("v1.0.1")).Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-02")]
    public async Task O_que_se_assina_e_o_que_se_leu_mesmo_que_a_main_ande_ou_outro_nome_se_passe_por_ela()
    {
        // Dados uma etiqueta e um ramo com o nome da main, outro ramo como padrão do repositório e um commit trocado por outro
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        var shown = await computer.ReleaseAsync("fix: o que a pessoa leu", ("src/a.cs", "a"));
        var disguise = await github.GitAsync("commit-tree", $"{shown}^{{tree}}", "-p", computer.FirstCommit, "-m", "docs: nada demais");
        await github.GitAsync("push", "--quiet", "origin", $"{disguise}:refs/replace/{shown}");
        foreach (var name in new[] { "refs/tags/main", "refs/tags/origin/main", "refs/heads/origin/main", "refs/heads/outro" })
        {
            await github.GitAsync("push", "--quiet", "origin", $"{computer.FirstCommit}:{name}");
        }

        await github.RemoteGitAsync("symbolic-ref", "HEAD", "refs/heads/outro");

        // E uma main que anda enquanto a pessoa lê
        var later = await github.CommitAsync("feat!: entrou depois", ("deploy/depois.sh", "id"));
        await github.GitAsync("push", "--quiet", "origin", $"{later}:refs/heads/depois");
        string[] move = ["/usr/bin/git", "--git-dir", github.BareRepository, "update-ref", "refs/heads/main", later];
        github.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        var session = await computer.PublishAsync(new Reply(Questions.Number, "\n", Before: move));

        // Então o commit assinado é o da lista
        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        session.BeforePassword().Should().Contain("fix: o que a pessoa leu").And.NotContain("entrou depois").And.NotContain("nada demais");
        var (message, commit) = await computer.ReadTagAsync("v1.0.1");
        commit.Should().Be(shown);
        message.Should().EndWith($"@{FakeGitHubServer.DigestOf(shown)}");
    }

    private static async Task AddTagAsync(PublishingComputer computer, string kind, string name, string commit)
    {
        var github = computer.GitHub;
        switch (kind)
        {
            case "sem assinatura":
                await github.TagAsync(key: null, name, commit);
                break;
            case "leve, sem mensagem":
                await github.GitAsync("push", "--quiet", "origin", $"{commit}:refs/tags/{name}");
                break;
            case "assinada com outra chave":
                await github.TagAsync(await computer.NewKeyAsync("estranha"), name, commit);
                break;
            case "assinada, com outro nome":
                await github.RemoteGitAsync("update-ref", $"refs/tags/{name}", "refs/tags/v1.0.0");
                break;
            case "assinada e mexida depois":
                await github.RunInCloneAsync(
                    $"""
                    changed="$(git cat-file tag v1.0.0 | sed 's/^object .*/object {commit}/; s/v1\.0\.0/{name}/' | git hash-object -t tag -w --stdin)"
                    git push -q origin "$changed:refs/tags/{name}"
                    """);
                break;
            case "assinada, fora da main":
                var outside = await github.GitAsync("commit-tree", $"{commit}^{{tree}}", "-p", commit, "-m", "fix: fora");
                await github.TagAsync(computer.OpenKey, name, outside);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "etiqueta que o teste não conhece");
        }
    }
}
