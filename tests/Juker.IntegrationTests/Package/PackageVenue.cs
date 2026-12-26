using System.Text;
using System.Text.RegularExpressions;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Um bar criado dentro do pacote, pelo comando dele, para um teste do ensaio (SPEC-0036): comandas 1–300, uma pessoa na equipe e
/// nenhuma playlist da casa.
/// </summary>
internal sealed partial class PackageVenue
{
    // O código do vídeo diz ao player falso do E2E que ele é normal, de 180 s
    private const string Songs =
        """
        titulo;artista;tipo;youtube;duracao;casa
        Evidências;Ensaio Geral;clipe;nor180-evid;3:00;
        Marés;Ensaio Geral;clipe;nor180-mare;3:00;
        Varanda;Ensaio Geral;clipe;nor180-vara;3:00;
        Neon;Ensaio Geral;clipe;nor180-neon;3:00;
        """;

    private PackageVenue(string slug, string userName, string password)
    {
        Slug = slug;
        UserName = userName;
        Password = password;
    }

    public string Slug { get; }

    public string UserName { get; }

    /// <summary>A senha que o comando mostrou.</summary>
    public string Password { get; }

    /// <summary>
    /// Cria o bar, com slug e usuário sorteados, e importa 4 músicas do artista "Ensaio Geral", entre elas "Evidências". São as mesmas
    /// 4, com os mesmos códigos de vídeo, em todos os bares do pacote: o catálogo é um só, e a busca não pode trazer duas iguais.
    /// </summary>
    public static async Task<PackageVenue> CreateAsync(BarPackage package, CancellationToken cancellationToken)
    {
        var slug = $"ensaio-{PackageFolder.RandomLetters()}";
        var userName = $"gil-{slug}";
        await AdminAsync("", "venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300");
        var staff = await AdminAsync("", "staff", "--venue", slug, "--user", userName, "--name", "gil");
        await AdminAsync(Songs, "import-catalog", "--file", "-", "--venue", slug);
        return PasswordLine().Match(staff) is { Success: true } match
            ? new PackageVenue(slug, userName, match.Groups["password"].Value)
            : throw new InvalidOperationException("O comando staff não mostrou a senha gerada.");

        async Task<string> AdminAsync(string input, params string[] arguments)
        {
            var result = await package.Folder.ComposeAsync(
                ["exec", "-T", "juker", "dotnet", "Juker.Host.dll", "admin", .. arguments], cancellationToken, Encoding.UTF8.GetBytes(input));
            return result.ExitCode == 0
                ? result.Output
                : throw new InvalidOperationException($"admin {arguments[0]} terminou com {result.ExitCode}:\n{result.Screen}");
        }
    }

    [GeneratedRegex(@"^Senha: (?<password>\S+)", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PasswordLine();
}
