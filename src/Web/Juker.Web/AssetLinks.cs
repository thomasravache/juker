#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0007): lança NotImplementedException até a implementação
namespace Juker.Web;

/// <summary>Endereço com impressão digital de cada arquivo de <c>wwwroot</c>; dá erro com arquivo que não existe (SPEC-0007).</summary>
public sealed class AssetLinks
{
    public string this[string path] => throw new NotImplementedException();
}
