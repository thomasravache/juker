using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Um celular que some no meio da resposta: lê o começo e derruba a conexão, com quase nada guardado do lado dele. O servidor
/// descobre ao escrever, e o texto do erro do sistema traz o endereço dos dois lados.
/// </summary>
internal static class VanishingClient
{
    /// <summary>Pede o caminho em HTTP/1.1 sobre TLS, some e devolve o endereço com que a conexão saiu.</summary>
    public static async Task<IPAddress> AskAndVanishAsync(IPAddress server, string host, string path, CancellationToken cancellationToken)
    {
        using var socket = new Socket(server.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
        {
            ReceiveBufferSize = 4096,
            LingerState = new LingerOption(enable: true, seconds: 0),
        };
        await socket.ConnectAsync(new IPEndPoint(server, 443), cancellationToken);
        var address = ((IPEndPoint)socket.LocalEndPoint!).Address;

        await using var network = new NetworkStream(socket, ownsSocket: false);
        await using var secure = new SslStream(network, leaveInnerStreamOpen: true);
        var options = new SslClientAuthenticationOptions
        {
            TargetHost = host,
            ApplicationProtocols = [SslApplicationProtocol.Http11],
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                certificate?.Issuer.Contains("Caddy Local Authority", StringComparison.Ordinal) == true,
        };
        await secure.AuthenticateAsClientAsync(options, cancellationToken);
        await secure.WriteAsync(Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: {host}\r\n\r\n"), cancellationToken);
        await secure.ReadExactlyAsync(new byte[100], cancellationToken);

        // Com o LingerState em zero, fechar é derrubar: o servidor recebe um RST.
        socket.Close();
        return address;
    }
}
