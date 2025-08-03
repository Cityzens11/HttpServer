using System.Text;
using HttpServer.HttpRequest;

namespace HttpServerTest
{
    public class HttpParserTests
    {
        private async Task<Request> ParseRequest(string request, int chunkSize)
        {
            var stream = new ChunkReader(request, chunkSize);
            return await new HttpRequestParser().RequestFromReaderAsync(stream);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(1024)]
        public async Task ShouldParseSimpleGetRequest(int chunkSize)
        {
            // Arrange
            var requestString = "GET /index.html HTTP/1.1\r\n" +
                                "Host: www.example.com\r\n" +
                                "User-Agent: TestClient/1.0\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Equal("GET", request.RequestLine?.Method);
            Assert.Equal("/index.html", request.RequestLine?.RequestTarget);
            Assert.Equal("HTTP/1.1", request.RequestLine?.HttpVersion);
            Assert.Equal(2, request.FieldLines.Count);
            Assert.Equal("www.example.com", request.FieldLines["host"]);
            Assert.Equal("TestClient/1.0", request.FieldLines["user-agent"]);
            Assert.Null(request.Body);
            Assert.Equal(RequestState.Done, request.State);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(15)] // Chunk size that splits the body
        [InlineData(1024)]
        public async Task ShouldParsePostRequestWithBody(int chunkSize)
        {
            // Arrange
            var body = "{\"name\":\"John Doe\",\"age\":30}";
            var requestString = "POST /api/users HTTP/1.1\r\n" +
                                "Host: api.example.com\r\n" +
                                $"Content-Length: {body.Length}\r\n" +
                                "Content-Type: application/json\r\n" +
                                "\r\n" +
                                body;

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Equal("POST", request.RequestLine?.Method);
            Assert.Equal(3, request.FieldLines.Count);
            Assert.Equal(body.Length.ToString(), request.FieldLines["content-length"]);
            Assert.NotNull(request.Body);
            Assert.Equal(body.Length, request.Body.Length);
            Assert.Equal(body, Encoding.UTF8.GetString(request.Body));
            Assert.Equal(RequestState.Done, request.State);
        }

        [Theory]
        [InlineData(1024)]
        public async Task ShouldHandleHeadersWithLeadingAndTrailingWhitespace(int chunkSize)
        {
            // Arrange
            var requestString = "GET /resource HTTP/1.1\r\n" +
                                "  Host:  www.example.com  \r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Single(request.FieldLines);
            Assert.True(request.FieldLines.ContainsKey("host"));
            Assert.Equal("www.example.com", request.FieldLines["host"]);
        }

        [Theory]
        [InlineData(5)]
        [InlineData(1024)]
        public async Task ShouldMergeDuplicateHeaderKeys(int chunkSize)
        {
            // Arrange
            var requestString = "GET /data HTTP/1.1\r\n" +
                                "Accept: text/plain\r\n" +
                                "Accept: application/json\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Single(request.FieldLines);
            Assert.Equal("text/plain, application/json", request.FieldLines["accept"]);
        }

        [Theory]
        [InlineData(1024)]
        public async Task ShouldParsePostRequestWithContentLengthZero(int chunkSize)
        {
            // Arrange
            var requestString = "POST /action HTTP/1.1\r\n" +
                                "Content-Length: 0\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Equal("POST", request.RequestLine?.Method);
            Assert.NotNull(request.Body);
            Assert.Empty(request.Body);
            Assert.Equal(RequestState.Done, request.State);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(50)]
        [InlineData(1024)]
        public async Task ShouldParseChunkedRequestWithSingleChunk(int chunkSize)
        {
            // Arrange
            var body = "Hello World";
            var requestString = "POST /upload HTTP/1.1\r\n" +
                                "Host: example.com\r\n" +
                                "Transfer-Encoding: chunked\r\n" +
                                "\r\n" +
                                $"{body.Length:X}\r\n" +
                                $"{body}\r\n" +
                                "0\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Equal("POST", request.RequestLine?.Method);
            Assert.Equal("chunked", request.FieldLines["transfer-encoding"]);
            Assert.NotNull(request.Body);
            Assert.Equal(body, Encoding.UTF8.GetString(request.Body));
            Assert.Equal(RequestState.Done, request.State);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(10)]
        [InlineData(1024)]
        public async Task ShouldParseChunkedRequestWithMultipleChunks(int chunkSize)
        {
            // Arrange
            var chunk1 = "Hello ";
            var chunk2 = "World";
            var requestString = "POST /upload HTTP/1.1\r\n" +
                                "Transfer-Encoding: chunked\r\n" +
                                "\r\n" +
                                $"{chunk1.Length:X}\r\n" +
                                $"{chunk1}\r\n" +
                                $"{chunk2.Length:X}\r\n" +
                                $"{chunk2}\r\n" +
                                "0\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.NotNull(request.Body);
            Assert.Equal("Hello World", Encoding.UTF8.GetString(request.Body));
            Assert.Equal(RequestState.Done, request.State);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(50)]
        [InlineData(1024)]
        public async Task ShouldParseChunkedRequestWithTrailers(int chunkSize)
        {
            // Arrange
            var body = "Test Data";
            var requestString = "POST /upload HTTP/1.1\r\n" +
                                "Host: example.com\r\n" +
                                "Transfer-Encoding: chunked\r\n" +
                                "Trailer: X-Checksum, X-Status\r\n" +
                                "\r\n" +
                                $"{body.Length:X}\r\n" +
                                $"{body}\r\n" +
                                "0\r\n" +
                                "X-Checksum: abc123\r\n" +
                                "X-Status: complete\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Equal("POST", request.RequestLine?.Method);
            Assert.NotNull(request.Body);
            Assert.Equal(body, Encoding.UTF8.GetString(request.Body));
            Assert.Equal(5, request.FieldLines.Count);
            Assert.Equal("abc123", request.FieldLines["x-checksum"]);
            Assert.Equal("complete", request.FieldLines["x-status"]);
            Assert.Equal(RequestState.Done, request.State);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(20)]
        [InlineData(1024)]
        public async Task ShouldParseChunkedRequestWithMultipleChunksAndTrailers(int chunkSize)
        {
            // Arrange
            var chunk1 = "First chunk ";
            var chunk2 = "Second chunk";
            var requestString = "POST /upload HTTP/1.1\r\n" +
                                "Transfer-Encoding: chunked\r\n" +
                                "Trailer: X-Total-Chunks, X-Final-Status\r\n" +
                                "\r\n" +
                                $"{chunk1.Length:X}\r\n" +
                                $"{chunk1}\r\n" +
                                $"{chunk2.Length:X}\r\n" +
                                $"{chunk2}\r\n" +
                                "0\r\n" +
                                "X-Total-Chunks: 2\r\n" +
                                "X-Final-Status: success\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.NotNull(request.Body);
            Assert.Equal("First chunk Second chunk", Encoding.UTF8.GetString(request.Body));
            Assert.Equal("2", request.FieldLines["x-total-chunks"]);
            Assert.Equal("success", request.FieldLines["x-final-status"]);
            Assert.Equal(RequestState.Done, request.State);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(10)]
        [InlineData(1024)]
        public async Task ShouldNotParseTrailersWhenNoTrailerHeader(int chunkSize)
        {
            // Arrange
            var body = "Data without trailer header";
            var requestString = "POST /upload HTTP/1.1\r\n" +
                                "Host: example.com\r\n" +
                                "Transfer-Encoding: chunked\r\n" +
                                "\r\n" +
                                $"{body.Length:X}\r\n" +
                                $"{body}\r\n" +
                                "0\r\n" +
                                "\r\n";

            // Act
            var request = await ParseRequest(requestString, chunkSize);

            // Assert
            Assert.Equal("POST", request.RequestLine?.Method);
            Assert.NotNull(request.Body);
            Assert.Equal(body, Encoding.UTF8.GetString(request.Body));
            Assert.Equal(2, request.FieldLines.Count);
            Assert.False(request.FieldLines.ContainsKey("x-custom-trailer"));
            Assert.Equal(RequestState.Done, request.State);
        }

        [Fact]
        public async Task ShouldThrowOnBodyLongerThanContentLength()
        {
            // Arrange
            var requestString = "POST /upload HTTP/1.1\r\n" +
                                "Content-Length: 9\r\n" +
                                "\r\n" +
                                "123456789EXTRA_DATA";

            // Act & Assert
            var ex = await Assert.ThrowsAsync<HttpRequestParseException>(() => ParseRequest(requestString, 1024));
            Assert.Equal("Http body length is greater than defined in content-length value", ex.Message);
        }

        [Fact]
        public async Task ShouldThrowOnUnsupportedHttpVersion()
        {
            // Arrange
            var requestString = "GET / HTTP/2.0\r\n\r\n";

            // Act & Assert
            var ex = await Assert.ThrowsAsync<HttpRequestParseException>(() => ParseRequest(requestString, 1024));
            Assert.Contains("Unsupported HTTP version", ex.Message);
        }

        [Fact]
        public async Task ShouldThrowOnInvalidHeaderFormatWithSpaceBeforeColon()
        {
            // Arrange
            var requestString = "GET / HTTP/1.1\r\n" +
                                "Host : www.bad-format.com\r\n" +
                                "\r\n";

            // Act & Assert
            var ex = await Assert.ThrowsAsync<HttpRequestParseException>(() => ParseRequest(requestString, 1024));
            Assert.Equal("Invalid request field line format, no whitespace between field name and colon is allowed.", ex.Message);
        }

        [Fact]
        public async Task ShouldThrowOnInvalidCharacterInFieldName()
        {
            // Arrange
            var requestString = "GET / HTTP/1.1\r\n" +
                                "Invalid<Key>: value\r\n" +
                                "\r\n";

            // Act & Assert
            var ex = await Assert.ThrowsAsync<HttpRequestParseException>(() => ParseRequest(requestString, 1024));
            Assert.Equal("Invalid character in request field name.", ex.Message);
        }
    }
}
