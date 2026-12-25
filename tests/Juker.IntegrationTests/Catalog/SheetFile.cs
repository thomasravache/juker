using System.Text;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Um <c>musicas.csv</c> numa pasta temporária só dele, apagado no fim.</summary>
internal sealed class SheetFile : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("juker-catalogo-");

    public SheetFile(byte[] content)
    {
        Path = System.IO.Path.Combine(_folder.FullName, "musicas.csv");
        File.WriteAllBytes(Path, content);
    }

    public SheetFile(string text)
        : this(Encoding.UTF8.GetBytes(text))
    {
    }

    public string Path { get; }

    /// <summary>A pasta do arquivo.</summary>
    public string Folder => _folder.FullName;

    public void Dispose()
    {
        File.Delete(Path);
        _folder.Delete();
    }
}
