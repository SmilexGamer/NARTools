// Copyright © 2010 "Da_FileServer"
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.

using System;
using System.IO;

namespace Nexon
{
    /// <summary>
    /// Decompresses an LZF block. The block is decompressed into memory on the
    /// first read.
    /// </summary>
    public sealed class NexonArchiveFileDecompressStream : Stream
    {
        #region Fields

        private bool leaveOpen;
        private Stream baseStream;
        private long outputLength;

        private byte[] output;
        private int outputPosition;

        #endregion

        #region Constructors

        public NexonArchiveFileDecompressStream(Stream stream, long length)
            : this(stream, length, false)
        {
        }

        public NexonArchiveFileDecompressStream(Stream stream, long length, bool leaveOpen)
        {
            if (stream == null)
                throw new ArgumentNullException("stream");
            if (!stream.CanRead)
                throw new ArgumentException("Cannot read from stream.", "stream");

            if (length < 0 || length > int.MaxValue)
                throw new ArgumentOutOfRangeException("length");

            this.baseStream = stream;
            this.outputLength = length;
            this.leaveOpen = leaveOpen;
        }

        #endregion

        #region Properties

        public Stream BaseStream
        {
            get { return this.baseStream; }
        }

        public override bool CanRead
        {
            get { return true; }
        }

        public override bool CanSeek
        {
            get { return false; }
        }

        public override bool CanWrite
        {
            get { return false; }
        }

        public override long Length
        {
            get { return this.outputLength; }
        }

        public override long Position
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        #endregion

        #region Methods

        public override void Flush()
        {
            if (this.baseStream == null)
                throw new ObjectDisposedException(null, "The stream has been disposed.");
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null)
                throw new ArgumentNullException("buffer");
            if (offset < 0)
                throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || (offset + count) > buffer.Length)
                throw new ArgumentOutOfRangeException("count");
            if (this.baseStream == null)
                throw new ObjectDisposedException(null, "The stream has been disposed.");

            if (this.output == null)
                this.DecompressBlock();

            count = Math.Min(count, this.output.Length - this.outputPosition);
            Buffer.BlockCopy(this.output, this.outputPosition, buffer, offset, count);
            this.outputPosition += count;
            return count;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException("Cannot seek in stream.");
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException("Cannot write to stream.");
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException("Cannot write to stream.");
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing && this.baseStream != null && !this.leaveOpen)
                {
                    this.baseStream.Close();
                }
            }
            finally
            {
                this.baseStream = null;
                base.Dispose(disposing);
            }
        }

        private void DecompressBlock()
        {
            using (MemoryStream input = new MemoryStream())
            {
                byte[] buffer = new byte[8192];
                int length;
                while ((length = this.baseStream.Read(buffer, 0, buffer.Length)) > 0)
                    input.Write(buffer, 0, length);

                byte[] block = new byte[(int)this.outputLength];
                Lzf.Decompress(input.GetBuffer(), (int)input.Length, block);
                this.output = block;
            }
        }

        #endregion
    }
}
