using System.Net;
using System.Net.Sockets;
using HttpServer.HttpRequest;

namespace HttpServer
{
    public delegate Task Handler(Request request, Stream responseBody);

    internal class Server
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts;
        private readonly Handler _handler;
        private volatile bool _isClosed;

        private Server(TcpListener listener, Handler handler)
        {
            _listener = listener;
            _handler = handler;
            _isClosed = false;
            _cts = new CancellationTokenSource();
        }

        public static Server Serve(int port, Handler handler)
        {
            var listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            var server = new Server(listener, handler);

            _ = Task.Run(() => server.ListenAsync(), server._cts.Token);
            return server;
        }

        public void Shutdown()
        {
            if (_isClosed) return;

            _isClosed = true;
            _cts.Cancel();
            _listener.Stop();
        }

        private async Task ListenAsync()
        {
            try
            {
                while (!_isClosed)
                {
                    try
                    {
                        TcpClient client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                        
                        _ = Task.Run(() => HandleAsync(client), _cts.Token);
                    }
                    catch (ObjectDisposedException) when (_isClosed)
                    {
                        // Ignore if server is closed
                    }
                    catch (Exception ex)
                    {
                        if (!_isClosed)
                        {
                            Console.WriteLine($"Error accepting client: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_isClosed)
                {
                    Console.WriteLine($"Listen error: {ex.Message}");
                }
            }
        }

        private async Task HandleAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    Console.WriteLine($"Connection accepted from: {client.Client.RemoteEndPoint}");
                    var stream = client.GetStream();

                    Request request = await new HttpRequestParser().RequestFromReaderAsync(stream).ConfigureAwait(false);

                    Console.WriteLine("Request Line:");
                    Console.WriteLine($"- Method: {request.RequestLine.Method}");
                    Console.WriteLine($"- Target: {request.RequestLine.RequestTarget}");
                    Console.WriteLine($"- Version: {request.RequestLine.HttpVersion}");
                    Console.WriteLine("Headers:");
                    foreach (var fieldLine in request.FieldLines)
                    {
                        Console.WriteLine($"- {fieldLine.Key}: {fieldLine.Value}");
                    }
                    if (request.Body != null)
                    {
                        Console.WriteLine("Body:");
                        foreach (var el in request.Body)
                        {
                            Console.Write((char)el);
                        }
                        Console.WriteLine();
                    }

                    await _handler(request, stream).ConfigureAwait(false);
                }
                catch (HttpRequestParseException ex)
                {
                    Console.WriteLine($"--> Invalid request from {client.Client.RemoteEndPoint}: {ex.Message}");
                }
                catch (IOException ex)
                {
                    Console.WriteLine($"I/O Error from {client.Client.RemoteEndPoint}: {ex.Message}");
                }
                catch (OperationCanceledException)
                {
                    Console.WriteLine($"Timed out! Client {client.Client.RemoteEndPoint} didn't send data fast enough.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error handling client {client.Client.RemoteEndPoint}: {ex.Message}");
                }
                finally
                {
                    Console.WriteLine($"Connection closed from: {client.Client.RemoteEndPoint}");
                }
            }
        }
    }
}
