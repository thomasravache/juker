using System.Net;
using System.Net.Sockets;

namespace Juker.SharedKernel;

/// <summary>Chave de rede para os limites de tentativas: a mesma para quem está na mesma rede. Nunca vai para o log.</summary>
public static class NetworkKey
{
    private const int NetworkBytes = 8;

    /// <summary>O IPv4 inteiro, os 64 primeiros bits do IPv6 ou <c>unknown</c> sem endereço.</summary>
    public static string Of(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(NetworkBytes).Clear();
        return $"{new IPAddress(bytes)}/64";
    }
}
