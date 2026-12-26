using AwesomeAssertions;
using Juker.TestKit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O comando <c>youtube-csv</c> num host que fala com o YouTube falso (SPEC-0016).</summary>
internal static class YouTubeShortcuts
{
    /// <summary>A chave que as gravações exigem.</summary>
    public const string Key = "chave-de-teste";

    public const string NotFound = "Não achei essa playlist ou canal.";
    public const string NoAnswer = "O YouTube não respondeu. Tente de novo.";
    public const string NoQuota = "A cota de hoje do YouTube acabou. Tente amanhã.";
    public const string KeyRefused = "O YouTube recusou a chave (YouTube:ApiKey). Confira se ela está certa e ativa.";
    public const string NoKey = "Falta a chave do YouTube (YouTube:ApiKey).";

    /// <summary>Aponta o host para o servidor falso; sem chave quando ela é nula.</summary>
    public static JukerApiFactory UseYouTube(this JukerApiFactory factory, FakeHttpServer youtube, string? key = Key) =>
        factory.UseYouTube(new Uri(youtube.BaseUrl, "youtube/v3/"), key);

    /// <summary>Aponta o host para este endereço.</summary>
    public static JukerApiFactory UseYouTube(this JukerApiFactory factory, Uri baseUrl, string? key = Key)
    {
        factory.UseSetting("YouTube:BaseUrl", baseUrl.AbsoluteUri);
        if (key is not null)
        {
            factory.UseSetting("YouTube:ApiKey", key);
        }

        return factory;
    }

    public static string Playlist(string code) => $"https://www.youtube.com/playlist?list={code}";

    /// <summary>Monta a planilha, que tem de sair, e devolve a saída inteira e a conta.</summary>
    public static async Task<(string Csv, string Summary)> WriteSheetAsync(
        this JukerApiFactory factory, string source, params string[] options)
    {
        var result = await factory.RunAdminAsync(["youtube-csv", "--source", source, .. WithKind(options)]);
        result.ExitCode.Should().Be(0, "a planilha de {0} tem de sair. Erros:\n{1}", source, result.Error);
        return (result.Output, result.Error.TrimEnd());
    }

    /// <summary>Roda o comando, que tem de ser recusado com o stdout vazio, e devolve o texto do erro.</summary>
    public static async Task<string> RefuseSheetAsync(this JukerApiFactory factory, string source, params string[] options)
    {
        var result = await factory.RunAdminAsync(["youtube-csv", "--source", source, .. WithKind(options)]);
        result.ExitCode.Should().Be(1, "{0} tem de ser recusado", source);
        result.Output.Should().BeEmpty();
        return result.Error.TrimEnd();
    }

    /// <summary>As linhas da planilha, com o cabeçalho e sem o BOM.</summary>
    public static string[] Lines(string csv) =>
        csv.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n');

    /// <summary>As operações pedidas ao YouTube, na ordem: <c>channels</c>, <c>playlistItems</c> e <c>videos</c>.</summary>
    public static IEnumerable<string> Operations(this FakeHttpServer youtube) =>
        youtube.Requests.Select(request => request.Segments[^1]);

    // O tipo só aparece no teste em que ele importa.
    private static string[] WithKind(string[] options) =>
        options.Contains("--kind", StringComparer.Ordinal) ? options : ["--kind", "clipe", .. options];
}
