using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Leva a uma porta de <c>127.0.0.1</c> desta máquina quem chega por um arquivo de soquete. É como um contêiner alcança um servidor
/// falso do teste: o firewall da máquina não deixa o contêiner chegar às portas dela, e o soquete é só uma pasta dividida.
/// </summary>
internal sealed class HostDoor : IAsyncDisposable
{
    /// <summary>Um pedido maior que isto só pode ser o envio de um arquivo.</summary>
    public const int SmallestUpload = 16 * 1024;

    /// <summary>Em que ponto de um envio a conexão cai.</summary>
    internal enum Cut
    {
        /// <summary>Com parte do arquivo ainda por chegar.</summary>
        InTheMiddle,

        /// <summary>Com o arquivo inteiro lá, antes de a resposta passar.</summary>
        BeforeTheAnswer,
    }

    private readonly CancellationTokenSource _closing = new();
    private readonly ConcurrentBag<Task> _visits = [];
    private readonly Socket _listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly int _port;
    private readonly string _path;
    private readonly Task _accepting;
    private readonly ConcurrentQueue<Cut> _cuts = new();
    private CancellationTokenSource _line = new();

    public HostDoor(string path, int port)
    {
        _path = path;
        _port = port;
        _listener.Bind(new UnixDomainSocketEndPoint(path));
        _listener.Listen();
        _accepting = AcceptAsync();
    }

    public int Port => _port;

    /// <summary>A conexão dos próximos envios cai, um corte em cada um, nesta ordem.</summary>
    public void CutNextUploads(params Cut[] cuts)
    {
        foreach (var cut in cuts)
        {
            _cuts.Enqueue(cut);
        }
    }

    /// <summary>Cai tudo o que está ligado agora. Quem ligar depois passa.</summary>
    public async Task CutAllAsync()
    {
        var line = Interlocked.Exchange(ref _line, new CancellationTokenSource());
        await line.CancelAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _closing.CancelAsync();
        _listener.Dispose();
        await _accepting;
        await Task.WhenAll(_visits);
        File.Delete(_path);
        _closing.Dispose();
        _line.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                _visits.Add(CarryAsync(await _listener.AcceptAsync(_closing.Token)));
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // a porta fechou
        }
    }

    private async Task CarryAsync(Socket visitor)
    {
        using var server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        using (visitor)
        {
            try
            {
                await server.ConnectAsync(IPAddress.Loopback, _port, _closing.Token);

                // Quem corta de um lado corta do outro: é assim que o teste vê uma conexão que cai no meio
                using var cut = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token, _line.Token);
                var sent = 0L;
                var there = PumpAsync(visitor, server, cut, read => (sent += read) > SmallestUpload && IsCut(Cut.InTheMiddle));
                var back = PumpAsync(server, visitor, cut, _ => Interlocked.Read(ref sent) > SmallestUpload && IsCut(Cut.BeforeTheAnswer));
                await back;
                await cut.CancelAsync();
                await there;
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException)
            {
                // ninguém atende, ou a porta fechou
            }
        }
    }

    // Só vale uma vez.
    private bool IsCut(Cut where) => _cuts.TryPeek(out var next) && next == where && _cuts.TryDequeue(out _);

    private static async Task PumpAsync(Socket from, Socket to, CancellationTokenSource cut, Func<int, bool> isCut)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            while (await from.ReceiveAsync(buffer, cut.Token) is var read and > 0)
            {
                if (isCut(read))
                {
                    await cut.CancelAsync();
                    return;
                }

                for (var sent = 0; sent < read;)
                {
                    sent += await to.SendAsync(buffer.AsMemory(sent, read - sent), cut.Token);
                }
            }

            to.Shutdown(SocketShutdown.Send);
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            await cut.CancelAsync();
        }
    }
}
