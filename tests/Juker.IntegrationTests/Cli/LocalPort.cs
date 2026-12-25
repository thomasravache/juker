using System.Net;
using System.Net.Sockets;

namespace Juker.IntegrationTests.Cli;

/// <summary>Uma porta desta máquina reservada pelo teste enquanto o objeto existir: ninguém mais consegue abri-la.</summary>
internal sealed class LocalPort : IDisposable
{
    private readonly Socket _socket;

    private LocalPort(bool listening)
    {
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        _socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        if (listening)
        {
            _socket.Listen();
        }
    }

    public int Number => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <summary>Porta em uso por outro servidor.</summary>
    public static LocalPort Busy() => new(listening: true);

    /// <summary>Porta em que ninguém atende: a conexão é recusada na hora.</summary>
    public static LocalPort Closed() => new(listening: false);

    /// <summary>Um banco nesta porta, com a senha informada.</summary>
    public string Database(string password) =>
        $"Host=127.0.0.1;Port={Number};Database=juker;Username=juker;Password={password}";

    public void Dispose() => _socket.Dispose();
}
