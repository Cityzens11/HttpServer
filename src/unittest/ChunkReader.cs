using System.Text;

namespace HttpServerTest
{
    public class ChunkReader : Stream
    {
        private readonly string _data;
        private readonly int _numBytesPerRead;
        private int _pos;

        public ChunkReader(string data, int numBytesPerRead)
        {
            _data = data;
            _numBytesPerRead = numBytesPerRead;
            _pos = 0;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_pos >= _data.Length)
            {
                return 0;
            }

            int endIndex = _pos + Math.Min(_numBytesPerRead, count);
            if (endIndex > _data.Length)
            {
                endIndex = _data.Length;
            }

            byte[] dataBytes = Encoding.UTF8.GetBytes(_data.Substring(_pos, endIndex - _pos));
            Array.Copy(dataBytes, 0, buffer, offset, dataBytes.Length);
            int bytesRead = dataBytes.Length;
            _pos += bytesRead;

            return bytesRead;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count).GetAwaiter().GetResult();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
