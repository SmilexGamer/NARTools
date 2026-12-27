// C# port of LibLZF 1.51 (lzf_c.c and lzf_d.c).
//
// Copyright (c) 2000-2005 Marc Alexander Lehmann <schmorp@schmorp.de>
//
// Redistribution and use in source and binary forms, with or without modifica-
// tion, are permitted provided that the following conditions are met:
//
//   1.  Redistributions of source code must retain the above copyright notice,
//       this list of conditions and the following disclaimer.
//
//   2.  Redistributions in binary form must reproduce the above copyright
//       notice, this list of conditions and the following disclaimer in the
//       documentation and/or other materials provided with the distribution.
//
//   3.  The name of the author may not be used to endorse or promote products
//       derived from this software without specific prior written permission.
//
// THIS SOFTWARE IS PROVIDED BY THE AUTHOR ``AS IS'' AND ANY EXPRESS OR IMPLIED
// WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MER-
// CHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.  IN NO
// EVENT SHALL THE AUTHOR BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPE-
// CIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO,
// PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS;
// OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
// WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTH-
// ERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED
// OF THE POSSIBILITY OF SUCH DAMAGE.

using System;
using System.IO;

namespace Nexon
{
    /// <summary>
    /// LibLZF block compression, as used by Nexon archives.
    /// </summary>
    /// <remarks>
    /// Nexon builds LibLZF with VERY_FAST=0 and HLOG=14. The compressor keeps
    /// the match selection of LibLZF 1.51, so it writes the same bytes as the
    /// official archives. LibLZF 3.x ends some blocks differently, so do not
    /// "update" this code to it.
    ///
    /// Compressed format:
    ///   000LLLLL (L+1 bytes)         ; literal run
    ///   LLLooooo oooooooo            ; back reference, length L+2
    ///   111ooooo LLLLLLLL oooooooo   ; back reference, length L+9
    /// </remarks>
    public static class Lzf
    {
        private const int HashLog = 14;
        private const int HashSize = 1 << HashLog;
        private const int MaxLiteral = 1 << 5;
        private const int MaxOffset = 1 << 13;
        private const int MaxReference = (1 << 8) + (1 << 3);

        /// <summary>
        /// Compresses a block of data.
        /// </summary>
        /// <param name="input">The buffer that holds the data.</param>
        /// <param name="length">The number of bytes to compress.</param>
        /// <param name="output">The compressed data, which starts at index zero.</param>
        /// <returns>The number of compressed bytes in <paramref name="output"/>.</returns>
        public static int Compress(byte[] input, int length, out byte[] output)
        {
            if (input == null)
                throw new ArgumentNullException("input");
            if (length < 0 || length > input.Length)
                throw new ArgumentOutOfRangeException("length");

            // The worst case is only literal runs, with one extra byte each.
            output = new byte[checked(length + (length / MaxLiteral) + 1)];

            // Zero marks an unused slot: a match at the first input byte is
            // never used (LibLZF has the same rule).
            int[] hashTable = new int[HashSize];
            int ip = 0;
            int op = 0;
            int literal = 0;
            uint hash = length >= 2 ? (uint)((input[0] << 8) | input[1]) : 0;

            while (ip < length)
            {
                if (ip < length - 2)
                {
                    hash = (hash << 8) | input[ip + 2];
                    int slot = HashIndex(hash);
                    int reference = hashTable[slot];
                    hashTable[slot] = ip;

                    int distance = ip - reference - 1;
                    if (reference > 0
                        && distance < MaxOffset
                        && ip + 4 < length
                        && input[reference] == input[ip]
                        && input[reference + 1] == input[ip + 1]
                        && input[reference + 2] == input[ip + 2])
                    {
                        int maxLength = Math.Min(length - ip - 2, MaxReference);
                        int matchLength = 3;
                        while (matchLength < maxLength && input[reference + matchLength] == input[ip + matchLength])
                            ++matchLength;

                        op = WriteLiteral(input, ip, literal, output, op);
                        literal = 0;

                        int code = matchLength - 2;
                        if (code < 7)
                        {
                            output[op++] = (byte)((distance >> 8) | (code << 5));
                        }
                        else
                        {
                            output[op++] = (byte)((distance >> 8) | (7 << 5));
                            output[op++] = (byte)(code - 7);
                        }
                        output[op++] = (byte)distance;

                        // Hash every position of the match (VERY_FAST=0).
                        int matchEnd = ip + matchLength;
                        for (++ip; ip < matchEnd; ++ip)
                        {
                            hash = (hash << 8) | input[ip + 2];
                            hashTable[HashIndex(hash)] = ip;
                        }
                        continue;
                    }
                }

                ++literal;
                ++ip;
                if (literal == MaxLiteral)
                {
                    op = WriteLiteral(input, ip, literal, output, op);
                    literal = 0;
                }
            }

            return WriteLiteral(input, ip, literal, output, op);
        }

        /// <summary>
        /// Decompresses a block of data.
        /// </summary>
        /// <param name="input">The buffer that holds the compressed data.</param>
        /// <param name="length">The number of compressed bytes.</param>
        /// <param name="output">Receives the data. Its length must be the exact decompressed size.</param>
        /// <exception cref="InvalidDataException">The compressed data is damaged or has a different decompressed size.</exception>
        public static void Decompress(byte[] input, int length, byte[] output)
        {
            if (input == null)
                throw new ArgumentNullException("input");
            if (length < 0 || length > input.Length)
                throw new ArgumentOutOfRangeException("length");
            if (output == null)
                throw new ArgumentNullException("output");

            int ip = 0;
            int op = 0;
            while (ip < length && op < output.Length)
            {
                int control = input[ip++];
                if (control < MaxLiteral)
                {
                    int count = control + 1;
                    if (count > length - ip)
                        throw new InvalidDataException("Compressed data ends inside a literal run.");
                    if (count > output.Length - op)
                        throw new InvalidDataException("Compressed data is larger than the expected size.");

                    Buffer.BlockCopy(input, ip, output, op, count);
                    ip += count;
                    op += count;
                }
                else
                {
                    int count = control >> 5;
                    if (length - ip < (count == 7 ? 2 : 1))
                        throw new InvalidDataException("Compressed data ends inside a back reference.");
                    if (count == 7)
                        count += input[ip++];
                    count += 2;

                    int reference = op - ((control & 31) << 8) - input[ip++] - 1;
                    if (reference < 0)
                        throw new InvalidDataException("Back reference points before the start of the data.");
                    if (count > output.Length - op)
                        throw new InvalidDataException("Compressed data is larger than the expected size.");

                    // The ranges can overlap, so copy byte by byte.
                    for (int end = op + count; op < end; )
                        output[op++] = output[reference++];
                }
            }

            if (op != output.Length)
                throw new InvalidDataException("Compressed data is smaller than the expected size.");
            if (ip != length)
                throw new InvalidDataException("Compressed data is larger than the expected size.");
        }

        private static int HashIndex(uint hash)
        {
            return (int)(unchecked(((hash ^ (hash << 5)) >> (24 - HashLog)) - (hash * 5)) & (HashSize - 1));
        }

        /// <summary>
        /// Writes the literal run that ends before <paramref name="inputEnd"/>.
        /// Returns the new output position.
        /// </summary>
        private static int WriteLiteral(byte[] input, int inputEnd, int count, byte[] output, int outputOffset)
        {
            if (count == 0)
                return outputOffset;

            output[outputOffset++] = (byte)(count - 1);
            Buffer.BlockCopy(input, inputEnd - count, output, outputOffset, count);
            return outputOffset + count;
        }
    }
}
