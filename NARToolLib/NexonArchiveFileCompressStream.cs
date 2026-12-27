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
    /// Compresses the written data with LZF. A NAR entry is one LZF block, so
    /// the data is kept in memory and the output is written on dispose.
    /// </summary>
    public sealed class NexonArchiveFileCompressStream : Stream
    {
        #region Fields

        private bool leaveOpen;
        private Stream baseStream;
        private MemoryStream inputBuffer = new MemoryStream();

        #endregion

        #region Constructors

        public NexonArchiveFileCompressStream(Stream stream)
            : this(stream, false)
        {
        }

        public NexonArchiveFileCompressStream(Stream stream, bool leaveOpen)
        {
            if (stream == null)
                throw new ArgumentNullException("stream");
            if (!stream.CanWrite)
                throw new ArgumentException("Cannot write to stream.", "stream");

            this.baseStream = stream;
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
            get { return false; }
        }

        public override bool CanSeek
        {
            get { return false; }
        }

        public override bool CanWrite
        {
            get { return true; }
        }

        public override long Length
        {
            get { throw new NotSupportedException(); }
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

            // The output is only written on dispose, because a block can not be
            // compressed before all of its data is known.
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException("Cannot read from stream.");
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException("Cannot seek in stream.");
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException("Cannot set stream length.");
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (buffer == null)
                throw new ArgumentNullException("buffer");
            if (offset < 0)
                throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || (offset + count) > buffer.Length)
                throw new ArgumentOutOfRangeException("count");
            if (this.baseStream == null)
                throw new ObjectDisposedException(null, "The stream has been disposed.");

            this.inputBuffer.Write(buffer, offset, count);
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing && this.baseStream != null)
                {
                    byte[] output;
                    int length = Lzf.Compress(this.inputBuffer.GetBuffer(), (int)this.inputBuffer.Length, out output);
                    this.baseStream.Write(output, 0, length);
                }
            }
            finally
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
        }

        #endregion
    }
}
