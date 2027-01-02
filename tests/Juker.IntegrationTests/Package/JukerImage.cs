using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;

namespace Juker.IntegrationTests.Package;

/// <summary>A imagem do Juker deste repositório, num arquivo: ela não passa pelo Docker desta máquina.</summary>
[UnsupportedOSPlatform("windows")]
internal sealed class JukerImage : IAsyncDisposable
{
    /// <summary>O nome que ela tem dentro do arquivo.</summary>
    public const string Name = "juker:publicacao";

    private readonly string _folder = Directory.CreateDirectory(Path.Combine("/var/tmp", $"juker-teste-{PackageFolder.RandomLetters()}")).FullName;

    private JukerImage()
    {
    }

    public string Archive => Path.Combine(_folder, "juker.tar.gz");

    public static async Task<JukerImage> BuildAsync(CancellationToken cancellationToken)
    {
        var image = new JukerImage();
        try
        {
            var parts = Name.Split(':');
            var build = await ChildProcess.RunAsync(
                "dotnet",
                [
                    "publish", RepositoryPaths.Combine("src", "Juker.Host", "Juker.Host.csproj"), "-c", "Release", "-t:PublishContainer",
                    $"-p:ContainerRepository={parts[0]}", $"-p:ContainerImageTag={parts[1]}", $"-p:ContainerArchiveOutputPath={image.Archive}",
                    "--artifacts-path", Path.Combine(image._folder, "montagem"),
                ],
                RepositoryPaths.Root,
                cancellationToken);
            build.ExitCode.Should().Be(0, "a imagem do Juker precisa ser montada. Tela:\n{0}", build.Screen);
            return image;
        }
        catch
        {
            await image.DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        Directory.Delete(_folder, recursive: true);
        return ValueTask.CompletedTask;
    }
}
