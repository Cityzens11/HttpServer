using System.Text;

namespace HttpServer.HttpResponse
{
    public static class HttpResponseHelper
    {
        public static async Task WriteStatusLineAsync(Stream writer, StatusCode statusCode)
        {
            string reasonPhrase = statusCode switch
            {
                StatusCode.Ok => "OK",
                StatusCode.BadRequest => "Bad Request",
                StatusCode.InternalServerError => "Internal Server Error",
                _ => string.Empty
            };
            string statusLine = $"HTTP/1.1 {(int)statusCode} {reasonPhrase}\r\n";
            byte[] statusLineBytes = Encoding.UTF8.GetBytes(statusLine);
            await writer.WriteAsync(statusLineBytes).ConfigureAwait(false);
        }

        public static async Task WriteHeadersAsync(Stream writer, Dictionary<string, string> headers)
        {
            foreach (var header in headers)
            {
                string headerLine = $"{header.Key}: {header.Value}\r\n";
                byte[] headerBytes = Encoding.UTF8.GetBytes(headerLine);
                await writer.WriteAsync(headerBytes).ConfigureAwait(false);
            }
            await writer.WriteAsync(Encoding.UTF8.GetBytes("\r\n")).ConfigureAwait(false);
        }

        public static async Task WriteBodyAsync(Stream writer, byte[] body)
        {
            await writer.WriteAsync(body).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
        }

        public static async Task WriteChunkedBodyAsync(Stream writer, byte[] body, int chunkSize = 4096)
        {
            int offset = 0;
            while (offset < body.Length)
            {
                int currentChunkSize = Math.Min(chunkSize, body.Length - offset);

                string chunkSizeHex = currentChunkSize.ToString("X");
                await writer.WriteAsync(Encoding.UTF8.GetBytes($"{chunkSizeHex}\r\n")).ConfigureAwait(false);

                await writer.WriteAsync(body.AsMemory(offset, currentChunkSize)).ConfigureAwait(false);

                await writer.WriteAsync(Encoding.UTF8.GetBytes("\r\n")).ConfigureAwait(false);

                offset += currentChunkSize;
            }

            await writer.WriteAsync(Encoding.UTF8.GetBytes("0\r\n")).ConfigureAwait(false);

            await writer.WriteAsync(Encoding.UTF8.GetBytes("\r\n")).ConfigureAwait(false);

            await writer.FlushAsync().ConfigureAwait(false);
        }

        public static async Task WriteChunkedBodyWithTrailersAsync(
            Stream writer,
            byte[] body,
            Dictionary<string, string>? trailers = null,
            int chunkSize = 4096)
        {
            int offset = 0;
            while (offset < body.Length)
            {
                int currentChunkSize = Math.Min(chunkSize, body.Length - offset);

                string chunkSizeHex = currentChunkSize.ToString("X");
                await writer.WriteAsync(Encoding.UTF8.GetBytes($"{chunkSizeHex}\r\n")).ConfigureAwait(false);

                await writer.WriteAsync(body.AsMemory(offset, currentChunkSize)).ConfigureAwait(false);

                await writer.WriteAsync(Encoding.UTF8.GetBytes("\r\n")).ConfigureAwait(false);

                offset += currentChunkSize;
            }

            await writer.WriteAsync(Encoding.UTF8.GetBytes("0\r\n")).ConfigureAwait(false);

            if (trailers != null && trailers.Count > 0)
            {
                foreach (var trailer in trailers)
                {
                    string trailerLine = $"{trailer.Key}: {trailer.Value}\r\n";
                    await writer.WriteAsync(Encoding.UTF8.GetBytes(trailerLine)).ConfigureAwait(false);
                }
            }

            await writer.WriteAsync(Encoding.UTF8.GetBytes("\r\n")).ConfigureAwait(false);

            await writer.FlushAsync().ConfigureAwait(false);
        }

        public static async Task WriteChunkedFileAsync(Stream writer, string filePath, int chunkSize = 65536)
        {
            using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            byte[] buffer = new byte[chunkSize];

            int bytesRead;
            while ((bytesRead = await fileStream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            {
                string chunkSizeHex = bytesRead.ToString("X");
                await writer.WriteAsync(Encoding.UTF8.GetBytes($"{chunkSizeHex}\r\n")).ConfigureAwait(false);

                await writer.WriteAsync(buffer.AsMemory(0, bytesRead)).ConfigureAwait(false);

                await writer.WriteAsync(Encoding.UTF8.GetBytes("\r\n")).ConfigureAwait(false);
            }

            await writer.WriteAsync(Encoding.UTF8.GetBytes("0\r\n")).ConfigureAwait(false);

            await writer.WriteAsync(Encoding.UTF8.GetBytes("\r\n")).ConfigureAwait(false);

            await writer.FlushAsync().ConfigureAwait(false);
        }

        public static Dictionary<string, string> GetDefaultHeaders(int contentLength)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Content-Length", contentLength.ToString() },
                { "Connection", "close" },
                { "Content-Type", "text/plain" }
            };
        }

        public static Dictionary<string, string> GetChunkedHeaders(string? trailerHeaders = null)
        {
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Transfer-Encoding", "chunked" },
                { "Connection", "close" },
                { "Content-Type", "text/plain" }
            };

            if (!string.IsNullOrEmpty(trailerHeaders))
            {
                headers["Trailer"] = trailerHeaders;
            }

            return headers;
        }
    }
}
