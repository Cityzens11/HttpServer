using System.Text;
using HttpServer.HttpResponse;

namespace HttpServer
{
    internal class Program
    {
        private static readonly byte[] SuccessResponse = Encoding.UTF8.GetBytes(
           "<html>\r\n" +
           "  <head>\r\n" +
           "    <title>200 OK</title>\r\n" +
           "  </head>\r\n" +
           "  <body>\r\n" +
           "    <h1>Success!</h1>\r\n" +
           "    <p>Success Response.</p>\r\n" +
           "  </body>\r\n" +
           "</html>\r\n");

        private static readonly byte[] BadRequestResponse = Encoding.UTF8.GetBytes(
            "<html>\r\n" +
            "  <head>\r\n" +
            "    <title>400 Bad Request</title>\r\n" +
            "  </head>\r\n" +
            "  <body>\r\n" +
            "    <h1>Bad Request</h1>\r\n" +
            "    <p>Bad Request Response.</p>\r\n" +
            "  </body>\r\n" +
            "</html>\r\n");

        private static readonly byte[] InternalServerErrorResponse = Encoding.UTF8.GetBytes(
            "<html>\r\n" +
            "  <head>\r\n" +
            "    <title>500 Internal Server Error</title>\r\n" +
            "  </head>\r\n" +
            "  <body>\r\n" +
            "    <h1>Internal Server Error</h1>\r\n" +
            "    <p>Internal Server Error Response.</p>\r\n" +
            "  </body>\r\n" +
            "</html>\r\n");

        private const int Port = 42069;

        static async Task Main(string[] args)
        {
            try
            {
                var server = Server.Serve(Port, async (request, responseStream) =>
                {
                    string path = request.RequestLine.RequestTarget;
                    var headers = HttpResponseHelper.GetDefaultHeaders(0);
                    headers["Content-Type"] = "text/html";
                    
                    switch (path)
                    {
                        case "/yourproblem":
                        {
                            await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.BadRequest);

                            headers["Content-Length"] = BadRequestResponse.Length.ToString();
                            await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);

                            await HttpResponseHelper.WriteBodyAsync(responseStream, BadRequestResponse);
                            break;
                        }
                        case "/myproblem":
                        {
                            await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.InternalServerError);

                            headers["Content-Length"] = InternalServerErrorResponse.Length.ToString();
                            await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);

                            await HttpResponseHelper.WriteBodyAsync(responseStream, InternalServerErrorResponse);
                            break;
                        }
                        case "/chunked":
                        {
                            try
                            {
                                string videoPath = @"C:\Users\Mukhammadsobir_Mirza\yt\vim.mp4";

                                if (!File.Exists(videoPath))
                                {
                                    await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.BadRequest);
                                    var errorBody = Encoding.UTF8.GetBytes("File not found");
                                    headers = HttpResponseHelper.GetDefaultHeaders(errorBody.Length);
                                    await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);
                                    await HttpResponseHelper.WriteBodyAsync(responseStream, errorBody);
                                    break;
                                }

                                await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.Ok);
                                headers = HttpResponseHelper.GetChunkedHeaders();
                                headers["Content-Type"] = "video/mp4";
                                headers["Cache-Control"] = "no-cache";
                                await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);

                                await HttpResponseHelper.WriteChunkedFileAsync(responseStream, videoPath);
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"Error loading video: {ex.Message}");
                                await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.InternalServerError);
                                headers = HttpResponseHelper.GetDefaultHeaders(InternalServerErrorResponse.Length);
                                headers["Content-Type"] = "text/html";
                                await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);
                                await HttpResponseHelper.WriteBodyAsync(responseStream, InternalServerErrorResponse);
                            }
                            break;
                        }
                        case "/gachi":
                        {
                            try
                            {
                                string videoPath = @"C:\Users\Mukhammadsobir_Mirza\yt\gachi.webm";

                                if (!File.Exists(videoPath))
                                {
                                    await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.BadRequest);
                                    var errorBody = Encoding.UTF8.GetBytes("File not found");
                                    headers = HttpResponseHelper.GetDefaultHeaders(errorBody.Length);
                                    await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);
                                    await HttpResponseHelper.WriteBodyAsync(responseStream, errorBody);
                                    break;
                                }

                                await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.Ok);
                                headers = HttpResponseHelper.GetChunkedHeaders();
                                headers["Content-Type"] = "video/webm";
                                headers["Cache-Control"] = "no-cache";
                                await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);

                                await HttpResponseHelper.WriteChunkedFileAsync(responseStream, videoPath);
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"Error loading video: {ex.Message}");
                                await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.InternalServerError);
                                headers = HttpResponseHelper.GetDefaultHeaders(InternalServerErrorResponse.Length);
                                headers["Content-Type"] = "text/html";
                                await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);
                                await HttpResponseHelper.WriteBodyAsync(responseStream, InternalServerErrorResponse);
                            }
                            break;
                        }
                        case "/chunked-with-trailers":
                        {
                            await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.Ok);
                            headers = HttpResponseHelper.GetChunkedHeaders("X-Checksum, X-Status");
                            headers["Content-Type"] = "text/html";
                            await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);

                            var trailers = new Dictionary<string, string>
                            {
                                { "X-Checksum", "abc123" },
                                { "X-Status", "complete" }
                            };
                            await HttpResponseHelper.WriteChunkedBodyWithTrailersAsync(responseStream, SuccessResponse, trailers, chunkSize: 50);
                            break;
                        }
                        default:
                        {
                            await HttpResponseHelper.WriteStatusLineAsync(responseStream, StatusCode.Ok);

                            headers["Content-Length"] = SuccessResponse.Length.ToString();
                            await HttpResponseHelper.WriteHeadersAsync(responseStream, headers);

                            await HttpResponseHelper.WriteBodyAsync(responseStream, SuccessResponse);
                            break;
                        }
                    }
                });
                Console.WriteLine($"Server started on port {Port}");

                using var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (s, e) =>
                {
                    Console.WriteLine("Received shutdown signal (Ctrl+C)");
                    e.Cancel = true;
                    cts.Cancel();
                };

                await Task.Delay(Timeout.Infinite, cts.Token).ContinueWith(_ =>
                {
                    server.Shutdown();
                    Console.WriteLine("Server gracefully stopped");
                }, TaskContinuationOptions.OnlyOnCanceled);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error starting server: {ex.Message}");
            }
        }
    }
}
