using System.Text;

namespace Juker.CiTests.Server;

/// <summary>Um pedido ao <c>porteiro</c> e o que o <c>publicar-app</c> responderia a ele.</summary>
/// <param name="Command">O que chega em <c>SSH_ORIGINAL_COMMAND</c>, ou nulo quando a variável não existe.</param>
/// <param name="Reply">A frase do <c>publicar-app</c>.</param>
/// <param name="ReplyCode">A saída do <c>publicar-app</c>.</param>
/// <param name="Noise">O que o <c>sudo</c> ou o <c>publicar-app</c> deixam escapar como erro.</param>
internal sealed record DoorkeeperRequest(byte[]? Command, string Reply = "Nada no ar ainda.", int ReplyCode = 0, string Noise = "")
{
    public static DoorkeeperRequest Of(string command) => new(Encoding.UTF8.GetBytes(command));
}
