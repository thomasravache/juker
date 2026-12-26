using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Juker.IntegrationTests.Package;

/// <summary>As portas e as sub-redes de um pacote de teste, que não podem bater com as de outro pacote nesta máquina.</summary>
internal sealed record PackageNetwork(int HttpPort, int HttpsPort, string SubnetV4, string SubnetV6)
{
    private const int LastSubnet = 254;

    private static int _subnet = RandomNumberGenerator.GetInt32(1, LastSubnet + 1);

    public static PackageNetwork Next()
    {
        var subnet = _subnet;
        _subnet = subnet == LastSubnet ? 1 : subnet + 1;

        var http = FreePort();
        int https;
        do
        {
            https = FreePort();
        }
        while (https == http);

        return new PackageNetwork(http, https, $"10.213.{subnet}.0/24", $"fd00:6a75:{subnet}::/64");
    }

    // Entre 20000 e 32767: abaixo da faixa que o Linux dá sozinho às conexões de saída.
    private static int FreePort()
    {
        while (true)
        {
            var port = RandomNumberGenerator.GetInt32(20_001, 32_768);
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
                return port;
            }
            catch (SocketException)
            {
                // Porta ocupada: sorteia outra.
            }
        }
    }
}
