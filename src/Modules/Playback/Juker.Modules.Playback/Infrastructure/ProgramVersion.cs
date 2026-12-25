using System.Security.Cryptography;
using System.Text;

namespace Juker.Modules.Playback.Infrastructure;

/// <summary>A versão do programa, para a TV saber que ele mudou e recarregar.</summary>
public static class ProgramVersion
{
    private const int Letters = 16;

    private static readonly Lazy<string> OfThisProgram = new(() => Of(AppContext.BaseDirectory));

    /// <summary>A versão deste programa, calculada uma vez: os arquivos dele não mudam com ele rodando.</summary>
    internal static string Current => OfThisProgram.Value;

    /// <summary>16 letras do SHA-256 dos arquivos <c>Juker.*</c> da pasta: nome e conteúdo, em ordem de nome.</summary>
    public static string Of(string folder)
    {
        using var all = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in new DirectoryInfo(folder).GetFiles("Juker.*").OrderBy(file => file.Name, StringComparer.Ordinal))
        {
            // O hash de cada parte, que tem sempre o mesmo tamanho: o fim de um nome não se confunde com o começo do conteúdo.
            all.AppendData(SHA256.HashData(Encoding.UTF8.GetBytes(file.Name)));
            using var content = file.OpenRead();
            all.AppendData(SHA256.HashData(content));
        }

        return Convert.ToHexStringLower(all.GetHashAndReset())[..Letters];
    }
}
