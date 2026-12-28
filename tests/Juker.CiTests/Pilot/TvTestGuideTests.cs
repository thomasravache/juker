using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Pilot;

/// <summary>
/// SPEC-0043:UT-02 — a página do teste na TV e o roteiro que a pessoa segue: nenhum caminho quebrado, os cinco comandos
/// prontos para copiar no Linux e no Windows, e a página sempre aberta por <c>localhost</c>.
/// </summary>
[Trait("Category", "Unit")]
public sealed partial class TvTestGuideTests
{
    private const string Page = "teste-tv.html";
    private const string Guide = "LEIA-ME.md";

    private static readonly string[] LinuxCommands =
    [
        "python3 -m http.server 8080 --bind 127.0.0.1",
        """google-chrome --user-data-dir="$HOME/teste-tv/perfil-controle" "http://localhost:8080/teste-tv.html?rodada=controle&seg=45" """.TrimEnd(),
        """google-chrome --user-data-dir="$HOME/teste-tv/perfil-premium" https://www.youtube.com""",
        """google-chrome --user-data-dir="$HOME/teste-tv/perfil-premium" "http://localhost:8080/teste-tv.html?rodada=premium&seg=45" """.TrimEnd(),
        """google-chrome --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble --user-data-dir="$HOME/teste-tv/perfil-premium" "http://localhost:8080/teste-tv.html?rodada=continua&seg=0&auto=1&voltas=3&lista=5NNi4JIwsCo,tfhwXKd1W_o,9Lxm0iSnKNc,hFCjGiawJi4,hzScwAhJY7s,8Qqof-Re98s,fJ9rUzIMcZQ" """.TrimEnd(),
    ];

    /// <summary>As três trocas que a SPEC-0043 manda fazer no Prompt de Comando.</summary>
    private static readonly string[] WindowsCommands =
    [
        .. LinuxCommands.Select(command => command
            .Replace("python3", "python", StringComparison.Ordinal)
            .Replace("google-chrome", """
                "C:\Program Files\Google\Chrome\Application\chrome.exe"
                """, StringComparison.Ordinal)
            .Replace("$HOME/teste-tv/", """%USERPROFILE%\teste-tv\""", StringComparison.Ordinal)),
    ];

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-02")]
    public void Pagina_so_pede_de_fora_o_script_do_player_e_nao_tem_caminho_local_quebrado()
    {
        // Dado todo src e href da página, no HTML e no script
        var references = SourceOrLink().Matches(Read(Page))
            .Select(match => (Attribute: match.Groups["attribute"].Value, Target: match.Groups["target"].Value))
            .ToList();

        // Então o único script de fora é o do player do YouTube
        references.Where(reference => reference.Attribute is "src" && !IsLocal(reference.Target)).Select(reference => reference.Target)
            .Should().Equal("https://www.youtube.com/iframe_api");

        // E todo caminho local existe
        references.Select(reference => reference.Target).Where(IsLocal).Where(IsMissing).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-02")]
    public void Links_e_enderecos_do_roteiro_levam_a_arquivos_que_existem()
    {
        // Dado o roteiro
        var guide = Read(Guide);

        // Então todo link local e todo arquivo aberto por http://localhost:8080 existem
        MarkdownLink().Matches(guide).Select(match => match.Groups["target"].Value).Where(IsLocal).Where(IsMissing)
            .Should().BeEmpty();
        var pages = LocalhostFile().Matches(guide).Select(match => match.Groups["file"].Value).ToList();
        pages.Should().NotBeEmpty("o roteiro abre a página por http://localhost:8080");
        pages.Where(IsMissing).Should().BeEmpty();

        // E nenhum endereço abre a página por IP ou direto do disco: o YouTube recusa os vídeos
        ForbiddenAddress().Matches(guide).Select(match => match.Value).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0043:UT-02")]
    public void Roteiro_tem_os_cinco_comandos_no_Linux_e_no_Windows()
    {
        // Dado as linhas prontas para copiar do roteiro (blocos de código)
        var commands = CodeLines(Read(Guide));

        // Então os cinco comandos estão lá, letra por letra, nas duas listas
        commands.Should().Contain(LinuxCommands);
        commands.Should().Contain(WindowsCommands);

        // E todo comando da rodada contínua abre em tela cheia e começa com som, sem clique
        commands.Where(command => command.Contains("rodada=continua", StringComparison.Ordinal)).Should().AllSatisfy(command =>
            command.Should().ContainAll("--kiosk", "--autoplay-policy=no-user-gesture-required", "auto=1"));
    }

    private static string Read(string file)
    {
        var path = RepositoryPaths.Combine("tools", "teste-tv", file);
        File.Exists(path).Should().BeTrue("o arquivo tools/teste-tv/{0} não existe", file);
        return File.ReadAllText(path);
    }

    private static List<string> CodeLines(string markdown)
    {
        var lines = new List<string>();
        var inBlock = false;
        foreach (var line in markdown.Split('\n').Select(line => line.Trim()))
        {
            if (line.StartsWith("```", StringComparison.Ordinal))
            {
                inBlock = !inBlock;
            }
            else if (inBlock)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    private static bool IsLocal(string target) => !ExternalOrAnchor().IsMatch(target);

    private static bool IsMissing(string target) =>
        !Path.Exists(RepositoryPaths.Combine("tools", "teste-tv", target.Split('?', '#')[0]));

    [GeneratedRegex("""\b(?<attribute>src|href)\s*=\s*["'](?<target>[^"']+)["']""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex SourceOrLink();

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex MarkdownLink();

    [GeneratedRegex(@"http://localhost:8080/(?<file>[A-Za-z0-9_./-]+)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex LocalhostFile();

    [GeneratedRegex(@"http://127\.0\.0\.1\S*|\bfile:/\S*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex ForbiddenAddress();

    [GeneratedRegex(@"^([a-z][a-z0-9+.-]*:|//|#)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex ExternalOrAnchor();
}
