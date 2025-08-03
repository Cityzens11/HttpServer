# HTTP Server

A lightweight HTTP/1.1 server implementation in C# with chunked transfer encoding and trailer support.

## Quick Start

```bash
dotnet run
# Server starts on http://localhost:42069

```

Path	                Description
/	                    Success page (200 OK)
/yourproblem	        Bad Request (400)
/myproblem	            Internal Server Error (500)
/chunked	            Streams vim.mp4 using chunked encoding
/gachi	                Streams gachi.webm using chunked encoding
/chunked-with-trailers	Chunked response with HTTP trailers

# Features

- HTTP/1.1 request parsing with state machine
- Content-Length and Chunked Transfer Encoding
- HTTP Trailers support
- Concurrent connections
- Video streaming
- Graceful shutdown (Ctrl+C)

```bash
# Basic request
curl http://localhost:42069/

# Download chunked video
curl http://localhost:42069/chunked -o video.mp4

# View chunked encoding details
curl -v http://localhost:42069/chunked-with-trailers
```

# Configuration

string videoPath = @"C:\Users\Mukhammadsobir_Mirza\yt\vim.mp4";

# Testing

```bash
dotnet test
```

# Project Structure

HttpServer/
├── Server.cs                 # TCP server
├── Program.cs               # Routes
├── HttpRequest/             # Request parsing
├── HttpResponse/            # Response helpers
└── Tests/                   # Unit tests