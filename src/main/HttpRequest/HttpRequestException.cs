namespace HttpServer.HttpRequest
{
    public class HttpRequestParseException : Exception
    {
        public HttpRequestParseException(string message) : base(message) { }
    }
}
