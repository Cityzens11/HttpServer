namespace HttpServer.HttpRequest
{
    public class RequestLine
    {
        public string Method { get; set; }
        public string RequestTarget { get; set; }
        public string HttpVersion { get; set; }
    }
}
