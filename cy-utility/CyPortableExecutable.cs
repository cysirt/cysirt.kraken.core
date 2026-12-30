using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32.SafeHandles;
using PeNet;
using PeNet.FileParser;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Portable executable for PeNet, read through an open file handle in blocks that are kept: PeNet reads single values
    /// all over the file, which is slow through a stream.
    /// </summary>
    /// <remarks>
    /// Behind the end of the file, e.g. of a truncated file, all values are zero.
    /// </remarks>
    internal sealed class CyPortableExecutable : IRawFile
    {
        private const int BlockSize = 64 * 1024;

        // 16 MB, enough for the headers, resources and function tables of most files
        private const int MaxBlocks = 256;

        private readonly SafeFileHandle _file;
        private readonly Dictionary<long, byte[]> _blocks = [];

        private CyPortableExecutable(SafeFileHandle file)
        {
            _file = file;
            Length = RandomAccess.GetLength(file);
        }

        public long Length { get; }

        /// <summary>
        /// Parses the file. PeNet reads the data on demand, the handle has to stay open.
        /// </summary>
        /// <returns>Null if the file is no portable executable.</returns>
        public static PeFile? Parse(SafeFileHandle file)
        {
            var rawFile = new CyPortableExecutable(file);

            // "MZ", offset of the PE header at 0x3C, "PE\0\0"
            if (rawFile.Length < 0x40 || rawFile.ReadUShort(0) != 0x5A4D || rawFile.ReadUInt(rawFile.ReadUInt(0x3C)) != 0x00004550)
            {
                return null;
            }

            try
            {
                return new PeFile(rawFile);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Damaged headers
                return null;
            }
        }

        public byte ReadByte(long offset)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(offset);

            return offset < Length ? GetBlock(offset / BlockSize)[offset % BlockSize] : (byte)0;
        }

        public ushort ReadUShort(long offset)
        {
            Span<byte> value = stackalloc byte[sizeof(ushort)];

            Read(offset, value);

            return BinaryPrimitives.ReadUInt16LittleEndian(value);
        }

        public uint ReadUInt(long offset)
        {
            Span<byte> value = stackalloc byte[sizeof(uint)];

            Read(offset, value);

            return BinaryPrimitives.ReadUInt32LittleEndian(value);
        }

        public ulong ReadULong(long offset)
        {
            Span<byte> value = stackalloc byte[sizeof(ulong)];

            Read(offset, value);

            return BinaryPrimitives.ReadUInt64LittleEndian(value);
        }

        public string ReadAsciiString(long offset)
        {
            var text = new StringBuilder();

            for (var value = ReadByte(offset); value != 0; value = ReadByte(++offset))
            {
                text.Append(value < 0x80 ? (char)value : '?');
            }

            return text.ToString();
        }

        public string ReadUnicodeString(long offset)
        {
            var text = new StringBuilder();

            for (var value = ReadUShort(offset); value != 0; value = ReadUShort(offset += sizeof(char)))
            {
                text.Append((char)value);
            }

            return text.ToString();
        }

        public string ReadUnicodeString(long offset, long length) => Encoding.Unicode.GetString(AsSpan(offset, length * sizeof(char)));

        // A copy
        public Span<byte> AsSpan(long offset, long length)
        {
            // Sizes of damaged headers
            ArgumentOutOfRangeException.ThrowIfGreaterThan(length, Length);

            var data = new byte[length];

            Read(offset, data);

            return data;
        }

        public byte[] ToArray() => AsSpan(0, Length).ToArray();

        // The collection never changes a file
        public void WriteByte(long offset, byte value) => throw new NotSupportedException();

        public void WriteBytes(long offset, Span<byte> bytes) => throw new NotSupportedException();

        public void WriteUShort(long offset, ushort value) => throw new NotSupportedException();

        public void WriteUInt(long offset, uint value) => throw new NotSupportedException();

        public void WriteULong(long offset, ulong value) => throw new NotSupportedException();

        public void RemoveRange(long offset, long length) => throw new NotSupportedException();

        public int AppendBytes(Span<byte> bytes) => throw new NotSupportedException();

        private void Read(long offset, Span<byte> data)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(offset);

            while (data.Length > 0 && offset < Length)
            {
                var source = GetBlock(offset / BlockSize).AsSpan((int)(offset % BlockSize));
                var count = Math.Min(source.Length, data.Length);

                source[..count].CopyTo(data);

                data = data[count..];
                offset += count;
            }

            data.Clear();
        }

        private byte[] GetBlock(long index)
        {
            if (_blocks.TryGetValue(index, out var block))
            {
                return block;
            }

            var position = index * BlockSize;

            block = new byte[Math.Min(BlockSize, Length - position)];

            for (var filled = 0; filled < block.Length;)
            {
                var read = RandomAccess.Read(_file, block.AsSpan(filled), position + filled);

                // Truncated since the file was opened
                if (read == 0)
                {
                    break;
                }

                filled += read;
            }

            if (_blocks.Count >= MaxBlocks)
            {
                _blocks.Clear();
            }

            _blocks.Add(index, block);

            return block;
        }
    }
}
