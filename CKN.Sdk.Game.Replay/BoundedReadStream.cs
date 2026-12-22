using System;
using System.IO;

namespace CKN.Sdk.Game.Replay
{
    /// <summary>
    /// Read-only wrapper that reports end of stream after <c>limit</c> bytes and remembers whether more data was available,
    /// so callers can distinguish "file too large" from "file truncated" without trusting length headers.
    /// </summary>
    internal sealed class BoundedReadStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _limit;
        private readonly byte[] _single = new byte[1];
        private long _read;

        public BoundedReadStream(Stream inner, long limit)
        {
            _inner = inner;
            _limit = limit;
        }

        public bool LimitExceeded { get; private set; }

        public long BytesRead => _read;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => _read;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0)
            {
                return 0;
            }

            long remaining = _limit - _read;
            if (remaining <= 0)
            {
                // Probe one byte: data beyond the limit means the stream is too large, not truncated.
                var probe = new byte[1];
                if (!LimitExceeded && _inner.Read(probe, 0, 1) > 0)
                {
                    LimitExceeded = true;
                }

                return 0;
            }

            int allowed = count < remaining ? count : (int)remaining;
            int read = _inner.Read(buffer, offset, allowed);
            _read += read;
            return read;
        }

        public override int ReadByte() => Read(_single, 0, 1) == 1 ? _single[0] : -1;

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
