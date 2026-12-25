using System.Net;

namespace Juker.SharedKernel;

/// <summary>Chave de rede para os limites de tentativas: a mesma para quem está na mesma rede. Nunca vai para o log.</summary>
public static class NetworkKey
{
    /// <summary>O IPv4 inteiro, os 64 primeiros bits do IPv6 ou <c>unknown</c> sem endereço.</summary>
    public static string Of(IPAddress? address) => throw new NotImplementedException();
}
