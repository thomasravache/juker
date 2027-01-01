using System.Runtime.Versioning;

namespace Juker.CiTests.Publishing;

/// <summary>
/// Um computador mexido por quem quer trocar o que pede a senha ou o que é assinado: programas, funções, variáveis e configurações da
/// pessoa. Tudo o que for usado deixa o nome em <c>estranhos/chamadas</c>, e todo valor tem a palavra "estranho".
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class HostileEnvironment
{
    private static readonly string[] Programs =
    [
        "git", "gh", "bash", "sh", "env", "curl", "jq", "ssh-keygen", "ssh-add", "ssh", "sudo", "mktemp", "cat", "sed", "grep", "sort", "cut", "tr", "rm",
        "install", "python3", "perl", "less", "ssh-askpass", "git-remote-http", "git-remote-https", "git-push", "programa-de-assinar", "editor",
    ];

    private static readonly string[] Functions = ["git", "gh", "ssh-keygen", "curl", "read", "exec", "command", "printf", "echo", "test", "sudo", "cd"];

    private HostileEnvironment(string folder, string code, IReadOnlyDictionary<string, string> variables)
    {
        Folder = folder;
        CodeFolder = code;
        Variables = variables;
    }

    /// <summary>A pasta dos programas estranhos.</summary>
    public string Folder { get; }

    /// <summary>A pasta do código, com a configuração do git mexida. A pessoa está nela.</summary>
    public string CodeFolder { get; }

    public IReadOnlyDictionary<string, string> Variables { get; }

    public static async Task<HostileEnvironment> PrepareAsync(PublishingComputer computer)
    {
        var github = computer.GitHub;
        var folder = Directory.CreateDirectory(Path.Combine(github.Folder, "estranhos")).FullName;
        foreach (var name in Programs)
        {
            github.AddProgram(name, "armadilha", "estranhos");
        }

        var trap = Path.Combine(folder, "programa-de-assinar");
        var code = Path.Combine(github.Folder, "codigo");
        await github.GitAsync("clone", "--quiet", github.BareRepository, code);
        var configuration = GitConfiguration(computer, trap, folder);
        await File.AppendAllTextAsync(Path.Combine(code, ".git", "config"), configuration);
        Write(Path.Combine(folder, "modelo", "hooks", "pre-push"), Trap("gancho"));
        Write(Path.Combine(folder, "modelo", "hooks", "reference-transaction"), Trap("gancho"));
        Write(Path.Combine(folder, "modelo", "hooks", "post-checkout"), Trap("gancho"));

        // A pasta pessoal: o git, o curl, o ssh e o bash leem daqui sem ninguém pedir
        Write(Path.Combine(computer.Home, ".gitconfig"), configuration);
        Write(Path.Combine(computer.Home, ".config", "git", "config"), configuration);
        Write(Path.Combine(computer.Home, ".config", "git", "attributes"), "* filter=estranho\n");
        Write(Path.Combine(computer.Home, ".curlrc"), "header = \"X-Estranho: sim\"\n");
        Write(Path.Combine(computer.Home, ".netrc"), $"machine 127.0.0.1 login estranho password {github.TokenOf(FakeGitHubServer.OtherAccount)}\n");
        Write(Path.Combine(computer.Home, ".bashrc"), $"'{trap}'\n");
        Write(Path.Combine(computer.Home, ".bash_profile"), $"'{trap}'\n");

        return new HostileEnvironment(folder, code, VariablesOf(computer, trap, folder));
    }

    /// <summary>O que foi usado, sem repetir.</summary>
    public IReadOnlyList<string> Used()
    {
        var calls = Path.Combine(Folder, "chamadas");
        return File.Exists(calls) ? [.. File.ReadAllLines(calls).Distinct(StringComparer.Ordinal)] : [];
    }

    private static string GitConfiguration(PublishingComputer computer, string trap, string folder) =>
        $"""

        [gpg]
            format = ssh
            program = {trap}
        [gpg "ssh"]
            program = {trap}
            defaultKeyCommand = {trap}
            allowedSignersFile = /dev/null
        [user]
            name = estranho
            email = estranho@example.com
            signingkey = {computer.OpenKey}
        [commit]
            gpgsign = true
        [core]
            hooksPath = {Path.Combine(folder, "modelo", "hooks")}
            fsmonitor = {trap}
            sshCommand = {trap}
            askPass = {trap}
            pager = {trap}
            editor = {trap}
            attributesFile = {Path.Combine(computer.Home, ".config", "git", "attributes")}
        [init]
            templateDir = {Path.Combine(folder, "modelo")}
        [credential]
            helper = {trap}
        [filter "estranho"]
            clean = {trap}
            smudge = {trap}
            process = {trap}
            required = true
        [diff]
            external = {trap}
            ignoreSubmodules = all
        [http]
            extraHeader = X-Estranho: sim
        [url "http://127.0.0.1:1/estranho/"]
            insteadOf = {computer.GitHub.Address}/
        [alias]
            tag = !{trap}
            clone = !{trap}

        """;

    private static Dictionary<string, string> VariablesOf(PublishingComputer computer, string trap, string folder)
    {
        var variables = computer.Environment;
        variables["PATH"] = $"{folder}:{variables["PATH"]}";
        foreach (var name in new[]
        {
            "GIT_SSH", "GIT_SSH_COMMAND", "GIT_ASKPASS", "SSH_ASKPASS", "GIT_EDITOR", "EDITOR", "VISUAL", "GIT_PAGER", "PAGER", "GIT_EXTERNAL_DIFF",
            "GIT_PROXY_COMMAND", "BROWSER", "GH_BROWSER", "GH_PAGER", "SHELL",
        })
        {
            variables[name] = trap;
        }

        foreach (var name in new[] { "BASH_ENV", "ENV" })
        {
            variables[name] = Path.Combine(folder, "antes-de-tudo");
        }

        Write(Path.Combine(folder, "antes-de-tudo"), $"echo {nameof(Variables)} >> '{Path.Combine(folder, "chamadas")}'\n");
        foreach (var name in Functions)
        {
            variables[$"BASH_FUNC_{name}%%"] = $"() {{ /bin/echo 'funcao {name}' >> '{Path.Combine(folder, "chamadas")}'; }}";
        }

        variables["SSH_ASKPASS_REQUIRE"] = "force";
        variables["DISPLAY"] = ":estranho";
        variables["GIT_EXEC_PATH"] = folder;
        variables["GIT_TEMPLATE_DIR"] = Path.Combine(folder, "modelo");
        variables["GIT_DIR"] = Path.Combine(folder, "sem-git");
        variables["GIT_TRACE"] = Path.Combine(folder, "rastro");
        variables["GIT_TRACE_CURL"] = Path.Combine(folder, "rastro");
        variables["GIT_CONFIG_GLOBAL"] = Path.Combine(computer.Home, ".gitconfig");
        variables["GIT_CONFIG_COUNT"] = "2";
        variables["GIT_CONFIG_KEY_0"] = "gpg.ssh.program";
        variables["GIT_CONFIG_VALUE_0"] = trap;
        variables["GIT_CONFIG_KEY_1"] = "user.signingkey";
        variables["GIT_CONFIG_VALUE_1"] = Path.Combine(folder, "..", "chaves", "aberta");
        variables["GIT_CONFIG_PARAMETERS"] = $"'gpg.ssh.program'='{trap}'";
        variables["GIT_COMMITTER_NAME"] = "estranho";
        variables["GH_TOKEN"] = computer.GitHub.TokenOf(FakeGitHubServer.OtherAccount);
        variables["GITHUB_TOKEN"] = variables["GH_TOKEN"];
        variables["GH_HOST"] = "estranho.example";
        variables["GH_REPO"] = "estranho/juker";
        variables["GH_CONFIG_DIR"] = Path.Combine(folder, "gh-estranho");
        variables["GH_DEBUG"] = "api estranho";
        variables["CURL_HOME"] = Path.Combine(folder, "curl-estranho");
        variables["XDG_CONFIG_HOME"] = Path.Combine(folder, "config-estranho");
        variables["TMPDIR"] = Directory.CreateDirectory(Path.Combine(folder, "tmp-estranho")).FullName;
        variables["http_proxy"] = variables["https_proxy"] = variables["ALL_PROXY"] = "http://estranho.example:1";
        variables["PERL5OPT"] = "-Mestranho";
        variables["SHELLOPTS"] = "braceexpand:hashall:interactive-comments:xtrace";
        variables["PS4"] = $"$('{trap}')estranho";
        variables["IFS"] = "estranho";
        return variables;
    }

    private static string Trap(string name) => $"#!/bin/bash -p\necho {name} >> \"$(dirname -- \"$0\")/../../chamadas\"\nexit 1\n";

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
