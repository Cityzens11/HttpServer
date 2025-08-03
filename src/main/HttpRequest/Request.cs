namespace HttpServer.HttpRequest
{
    public class Request
    {
        public RequestState State { get; set; } = RequestState.Initialized;

        public RequestLine RequestLine { get; set; }
        public Dictionary<string, string> FieldLines { get; set; } = [];
        public byte[] Body;
    }

    public enum RequestState
    {
        Initialized,
        RequestLineParsed,
        RequestFieldLinesParsed,
        ChunkedBodyParsed,
        Done
    }
}
