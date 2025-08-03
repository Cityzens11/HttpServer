using System.Text;

namespace HttpServer.HttpRequest
{
    public class HttpRequestParser
    {
        // byte numbers are in ASCII
        private static readonly byte[] NewLine = [13, 10];
        private static readonly byte Space = 32;
        private static readonly byte Colon = 58;
        private static readonly HashSet<byte> ValidSpecialFieldNameChars = [33, 35, 36, 37, 38, 39, 42, 43, 45, 46, 94, 95, 96, 124, 126];
        private static readonly string ContentLengthKey = "content-length";
        private static readonly string TransferEncodingKey = "transfer-encoding";
        private static readonly string TransferEncodingValue = "chunked";
        private static readonly string TrailersKey = "trailer";

        private bool IsChunked;
        private bool IsSizeLine;
        private int BodyPosition = 0;

        public async Task<Request> RequestFromReaderAsync(Stream reader)
        {
            const int inititalBufferSize = 8;
            byte[] buffer = new byte[inititalBufferSize];
            int readToIndex = 0;
            var request = new Request();

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120));

            while (request.State != RequestState.Done)
            {
                int bytesRead = await reader.ReadAsync(buffer.AsMemory(readToIndex), cts.Token);
                readToIndex += bytesRead;

                string tempBefore = Encoding.UTF8.GetString(buffer, 0, readToIndex);
                var (bytesParsed, error) = Parse(buffer.AsSpan(0, readToIndex), request);
                if (error != null)
                {
                    throw error;
                }

                if (bytesParsed > 0)
                {
                    buffer.AsSpan(bytesParsed, readToIndex - bytesParsed).CopyTo(buffer);
                    readToIndex -= bytesParsed;
                    string tempAfter = Encoding.UTF8.GetString(buffer, 0, readToIndex);
                }

                if (readToIndex == buffer.Length)
                {
                    Array.Resize(ref buffer, buffer.Length * 2);
                }
            }

            return request;
        }

        private (int BytesConsumed, Exception? Error) Parse(ReadOnlySpan<byte> buffer, Request httpRequest)
        {
            int totalBytesConsumed = 0;
            var currentBuffer = buffer;

            while (true)
            {
                if (httpRequest.State == RequestState.Done || currentBuffer.IsEmpty)
                {
                    break;
                }

                int consumedThisIteration = 0;

                switch (httpRequest.State)
                {
                    case RequestState.Initialized:
                    {
                        var (requestLine, consumed, err) = ParseRequestLine(currentBuffer);
                        if (err != null) return (0, err);

                        consumedThisIteration = consumed;
                        if (consumedThisIteration > 0)
                        {
                            httpRequest.RequestLine = requestLine!;
                            httpRequest.State = RequestState.RequestLineParsed;
                        }
                        break;
                    }

                    case RequestState.RequestLineParsed:
                    {
                        var (consumed, err) = ParseFieldLines(currentBuffer, httpRequest);
                        if (err != null) return (0, err);
                        consumedThisIteration = consumed;
                        break;
                    }

                    case RequestState.RequestFieldLinesParsed:
                    {
                        var (consumed, err) = IsChunked ? ParseChunkedBody(currentBuffer, httpRequest) : ParseBody(currentBuffer, httpRequest);
                        if (err != null) return (0, err);
                        consumedThisIteration = consumed;
                        break;
                    }

                    case RequestState.ChunkedBodyParsed:
                    {
                        var (consumed, err) = ParseTrailers(currentBuffer, httpRequest);
                        if (err != null) return (0, err);
                        consumedThisIteration = consumed;
                        break;
                    }
                }

                if (consumedThisIteration > 0)
                {
                    totalBytesConsumed += consumedThisIteration;
                    currentBuffer = currentBuffer[consumedThisIteration..];
                }
                else
                {
                    break;
                }
            }

            return (totalBytesConsumed, null);
        }

        private static (RequestLine? RequestLine, int BytesConsumed, Exception? Error) ParseRequestLine(ReadOnlySpan<byte> buffer)
        {
            int crlfIndex = buffer.IndexOf(NewLine);
            if (crlfIndex == -1)
            {
                return (null, 0, null); // Need more data
            }

            var line = buffer[..crlfIndex];
            int firstSpace = line.IndexOf(Space);
            int lastSpace = line.LastIndexOf(Space);

            if (firstSpace == -1 || lastSpace == -1 || firstSpace == lastSpace)
            {
                return (null, 0, new HttpRequestParseException("Invalid request line format."));
            }

            var methodSpan = line[..firstSpace];
            var targetSpan = line[(firstSpace + 1)..lastSpace];
            var versionSpan = line[(lastSpace + 1)..];

            foreach (byte b in methodSpan)
            {
                if (b < 'A' || b > 'Z')
                {
                    var invalidMethod = Encoding.UTF8.GetString(methodSpan);
                    return (null, 0, new HttpRequestParseException($"Invalid HTTP method '{invalidMethod}'."));
                }
            }

            if (!versionSpan.SequenceEqual("HTTP/1.1"u8.ToArray()))
            {
                var invalidVersion = Encoding.UTF8.GetString(versionSpan);
                return (null, 0, new HttpRequestParseException($"Unsupported HTTP version '{invalidVersion}'."));
            }

            var requestLine = new RequestLine
            {
                Method = Encoding.UTF8.GetString(methodSpan),
                RequestTarget = Encoding.UTF8.GetString(targetSpan),
                HttpVersion = Encoding.UTF8.GetString(versionSpan)
            };

            return (requestLine, crlfIndex + NewLine.Length, null);
        }

        private (int BytesConsumed, Exception? Error) ParseFieldLines(ReadOnlySpan<byte> buffer, Request request)
        {
            int totalConsumed = 0;
            var remainingBuffer = buffer;

            while (true)
            {
                if (remainingBuffer.StartsWith(NewLine))
                {
                    totalConsumed += NewLine.Length;
                    HandleContentLengthTransition(request);
                    return (totalConsumed, null);
                }

                var (consumed, error) = ParseFieldLine(remainingBuffer, request.FieldLines);

                if (error != null) 
                    return (0, error);
                if (consumed == 0) 
                    break;

                totalConsumed += consumed;
                remainingBuffer = remainingBuffer[consumed..];
            }

            return (totalConsumed, null);
        }

        private static (int BytesConsumed, Exception? Error) ParseFieldLine(ReadOnlySpan<byte> buffer, Dictionary<string, string> fieldLines)
        {
            int crlfIndex = buffer.IndexOf(NewLine);
            if (crlfIndex == -1)
            {
                return (0, null);
            }

            var line = buffer[..crlfIndex];
            int colonIndex = line.IndexOf(Colon);

            if (colonIndex <= 0) // Key cannot be empty
            {
                return (0, new HttpRequestParseException("Invalid request field line format."));
            }

            var fieldNameSpan = line[..colonIndex];
            var fieldValueSpan = line[(colonIndex + 1)..].Trim(Space);

            if (fieldNameSpan.EndsWith(" "u8.ToArray()))
            {
                return (0, new HttpRequestParseException("Invalid request field line format, no whitespace between field name and colon is allowed."));
            }
            fieldNameSpan = fieldNameSpan.Trim(Space);

            foreach (byte ch in fieldNameSpan)
            {
                if (!((ch >= '0' && ch <= '9') ||
                       (ch >= 'a' && ch <= 'z') ||
                       (ch >= 'A' && ch <= 'Z') ||
                       ValidSpecialFieldNameChars.Contains(ch)))
                {
                    return (0, new HttpRequestParseException("Invalid character in request field name."));
                }
            }

            string fieldName = Encoding.UTF8.GetString(fieldNameSpan).ToLowerInvariant();
            string fieldValue = Encoding.UTF8.GetString(fieldValueSpan);

            if (fieldLines.TryGetValue(fieldName, out var existingValue))
            {
                fieldLines[fieldName] = $"{existingValue}, {fieldValue}";
            }
            else
            {
                fieldLines[fieldName] = fieldValue;
            }

            return (crlfIndex + NewLine.Length, null);
        }

        private (int BytesConsumed, Exception? Error) ParseBody(ReadOnlySpan<byte> buffer, Request request)
        {
            int remainingBodySpace = request.Body.Length - BodyPosition;
            if (remainingBodySpace < buffer.Length)
            {
                return (0, new HttpRequestParseException($"Http body length is greater than defined in {ContentLengthKey} value"));
            }

            if (buffer.Length > 0)
            {
                buffer.CopyTo(request.Body.AsSpan(BodyPosition));
                BodyPosition += buffer.Length;
            }

            // End of request body
            if (BodyPosition == request.Body.Length)
            {
                request.State = RequestState.Done;
            }

            return (buffer.Length, null);
        }

        private (int BytesConsumed, Exception? Error) ParseChunkedBody(ReadOnlySpan<byte> buffer, Request request)
        {
            int crlfIndex = buffer.IndexOf(NewLine);
            if (crlfIndex == -1)
            {
                return (0, null);
            }

            if (IsSizeLine)
            {
                string sizeStr = Encoding.UTF8.GetString(buffer[..crlfIndex]);
                int size = Convert.ToInt32(sizeStr, 16);

                if (size == 0)
                {
                    if (request.FieldLines.TryGetValue(TrailersKey, out var _))
                    {
                        request.State = RequestState.ChunkedBodyParsed;
                        return (crlfIndex + 2, null);
                    }
                    else
                    {
                        request.State = RequestState.Done;
                        return (crlfIndex + 2, null);
                    }
                }

                if (request.Body == null)
                {
                    request.Body = new byte[size];
                }
                else
                {
                    Array.Resize(ref request.Body, request.Body.Length + size);
                }

                IsSizeLine = false;
            }
            else
            {
                buffer[..crlfIndex].CopyTo(request.Body.AsSpan(BodyPosition));
                BodyPosition += crlfIndex;
                IsSizeLine = true;
            }

            return (crlfIndex + 2, null);
        }

        private static (int BytesConsumed, Exception? Error) ParseTrailers(ReadOnlySpan<byte> buffer, Request request)
        {
            int totalConsumed = 0;
            var remainingBuffer = buffer;

            while (true)
            {
                if (remainingBuffer.StartsWith(NewLine))
                {
                    totalConsumed += NewLine.Length;
                    request.State = RequestState.Done;
                    return (totalConsumed, null);
                }

                var (consumed, error) = ParseFieldLine(remainingBuffer, request.FieldLines);

                if (error != null)
                    return (0, error);
                if (consumed == 0)
                    break;

                totalConsumed += consumed;
                remainingBuffer = remainingBuffer[consumed..];
            }

            return (totalConsumed, null);
        }

        private void HandleContentLengthTransition(Request request)
        {
            request.State = RequestState.RequestFieldLinesParsed;

            if (request.FieldLines.TryGetValue(ContentLengthKey, out var bodyLengthStr) &&
                int.TryParse(bodyLengthStr, out int bodyLength))
            {
                request.Body = new byte[bodyLength];
                IsChunked = false;
                if (bodyLength == 0)
                {
                    request.State = RequestState.Done;
                }
            }
            else if (request.FieldLines.TryGetValue(TransferEncodingKey, out var value))
            {
                if (value == TransferEncodingValue)
                {
                    IsChunked = true;
                    IsSizeLine = true;
                }
                else
                {
                    throw new HttpRequestParseException("Not supported encoding.");
                }
            }
            else
            {
                request.State = RequestState.Done;
            }
        }
    }
}
