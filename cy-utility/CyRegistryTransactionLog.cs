using System.Buffers.Binary;
using System.Numerics;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Applies the transaction logs of a registry hive file in memory, like Windows when it loads the hive. The latest
    /// changes are only in the logs if the hive was not unloaded, e.g. after a crash.
    /// </summary>
    /// <remarks>
    /// Not by the parser library: it also applies old entries that remain in a reused log and so reverts newer changes, and
    /// rejects entries that do not start with a hive bin.
    /// </remarks>
    internal static class CyRegistryTransactionLog
    {
        // Base block of a hive, followed by the hive bins; a log only has its first sector, followed by the entries
        private const int BaseBlockSize = 4096;
        private const int LogBaseBlockSize = 512;

        private const int EntryHeaderSize = 40;
        private const int PageReferenceSize = 8;

        // Offsets in the base block
        private const int PrimarySequence = 4;
        private const int SecondarySequence = 8;
        private const int FileType = 28;
        private const int HiveBinsSize = 40;
        private const int Checksum = 508;

        /// <param name="Hive">The hive file as it was if no entry could be applied.</param>
        /// <param name="Entries">Number of applied entries.</param>
        /// <param name="IsComplete">False if changes may be missing.</param>
        public sealed record Result(byte[] Hive, int Entries, bool IsComplete);

        // The entries that belong together, without old entries behind them
        private sealed record Log(byte[] Data, uint? FirstSequence, List<int> Entries, bool IsDamaged);

        /// <summary>
        /// Checks whether the latest changes may be only in the transaction logs.
        /// </summary>
        public static bool IsDirty(byte[] hive)
        {
            return hive.Length >= BaseBlockSize && (!HasValidBaseBlock(hive) || ReadUInt32(hive, PrimarySequence) != ReadUInt32(hive, SecondarySequence));
        }

        /// <param name="hive">Not changed.</param>
        /// <param name="logFiles">Content of the .LOG1 and .LOG2 files, without empty files.</param>
        public static Result Apply(byte[] hive, IEnumerable<byte[]> logFiles)
        {
            var logs = logFiles.Select(ReadLog).OrderBy(log => log.FirstSequence).ToList();
            var isComplete = !logs.Exists(log => log.IsDamaged && log.FirstSequence == null);
            var hasBaseBlock = HasValidBaseBlock(hive);
            var result = (byte[])hive.Clone();
            var entries = 0;
            uint next = 0;

            if (!hasBaseBlock)
            {
                // Without the sequence numbers of the hive, only the latest log is reliable
                logs.RemoveAll(log => log.Entries.Count == 0);
                isComplete &= logs.Count <= 1;
                logs = [.. logs.TakeLast(1)];

                if (logs.Count > 0)
                {
                    logs[0].Data.AsSpan(0, LogBaseBlockSize).CopyTo(result);
                    WriteUInt32(result, FileType, 0);
                }
            }

            foreach (var log in logs)
            {
                // Header not readable
                if (log.FirstSequence is not { } first)
                {
                    continue;
                }

                if (entries == 0 && hasBaseBlock && first < ReadUInt32(hive, SecondarySequence))
                {
                    // Old log, its changes are in the hive already
                    continue;
                }

                if (entries > 0 && first != next)
                {
                    isComplete = false;

                    break;
                }

                isComplete &= !log.IsDamaged;

                foreach (var offset in log.Entries)
                {
                    result = ApplyEntry(result, log.Data, offset);
                    entries++;
                }

                next = first + (uint)log.Entries.Count;

                // The next log would follow the missing entries
                if (log.IsDamaged)
                {
                    break;
                }
            }

            if (entries == 0)
            {
                return new Result(hive, 0, false);
            }

            WriteUInt32(result, PrimarySequence, next - 1);
            WriteUInt32(result, SecondarySequence, next - 1);
            WriteUInt32(result, Checksum, GetChecksum(result));

            return new Result(result, entries, isComplete);
        }

        private static Log ReadLog(byte[] data)
        {
            if (data.Length < LogBaseBlockSize || !HasValidBaseBlock(data))
            {
                // Zeros: never used
                return new Log(data, null, [], data.AsSpan().ContainsAnyExcept((byte)0));
            }

            var first = ReadUInt32(data, PrimarySequence);
            var entries = new List<int>();
            var offset = LogBaseBlockSize;

            while (offset <= data.Length - EntryHeaderSize && data.AsSpan(offset, 4).SequenceEqual("HvLE"u8))
            {
                // Otherwise an old entry of a reused log
                if (ReadUInt32(data, offset + 12) != first + (uint)entries.Count)
                {
                    break;
                }

                if (!IsValidEntry(data, offset))
                {
                    return new Log(data, first, entries, true);
                }

                entries.Add(offset);
                offset += (int)ReadUInt32(data, offset + 4);
            }

            return new Log(data, first, entries, entries.Count == 0);
        }

        private static bool IsValidEntry(byte[] data, int offset)
        {
            var size = ReadUInt32(data, offset + 4);
            var hiveBinsSize = ReadUInt32(data, offset + 16);
            var pages = ReadUInt32(data, offset + 20);

            if (size < EntryHeaderSize || size % LogBaseBlockSize != 0 || size > data.Length - offset ||
                hiveBinsSize == 0 || hiveBinsSize % BaseBlockSize != 0 || hiveBinsSize > int.MaxValue - BaseBlockSize || pages > (size - EntryHeaderSize) / PageReferenceSize)
            {
                return false;
            }

            var pageData = EntryHeaderSize + pages * (long)PageReferenceSize;

            for (var i = 0; i < pages; i++)
            {
                var reference = offset + EntryHeaderSize + i * PageReferenceSize;
                var pageSize = ReadUInt32(data, reference + 4);

                pageData += pageSize;

                if (pageData > size || ReadUInt32(data, reference) + (long)pageSize > hiveBinsSize)
                {
                    return false;
                }
            }

            // Of the pages, then of the header with the first hash
            var entry = data.AsSpan(offset, (int)size);

            return BinaryPrimitives.ReadUInt64LittleEndian(entry[24..]) == GetHash(entry[EntryHeaderSize..]) &&
                   BinaryPrimitives.ReadUInt64LittleEndian(entry[32..]) == GetHash(entry[..32]);        }

        private static byte[] ApplyEntry(byte[] hive, byte[] data, int offset)
        {
            var hiveBinsSize = ReadUInt32(data, offset + 16);
            var pages = (int)ReadUInt32(data, offset + 20);

            if (hive.Length < BaseBlockSize + (long)hiveBinsSize)
            {
                Array.Resize(ref hive, BaseBlockSize + (int)hiveBinsSize);
            }

            WriteUInt32(hive, HiveBinsSize, hiveBinsSize);

            var page = offset + EntryHeaderSize + pages * PageReferenceSize;

            for (var i = 0; i < pages; i++)
            {
                var reference = offset + EntryHeaderSize + i * PageReferenceSize;
                var pageSize = (int)ReadUInt32(data, reference + 4);

                data.AsSpan(page, pageSize).CopyTo(hive.AsSpan(BaseBlockSize + (int)ReadUInt32(data, reference)));

                page += pageSize;
            }

            return hive;
        }

        // Marvin32 with the start value of the registry, the length is a multiple of 4
        private static ulong GetHash(ReadOnlySpan<byte> data)
        {
            uint low = 0x7A4E55C5;
            uint high = 0x82EF4D88;

            for (; data.Length >= sizeof(uint); data = data[sizeof(uint)..])
            {
                low += BinaryPrimitives.ReadUInt32LittleEndian(data);
                Mix(ref low, ref high);
            }

            low += 0x80;
            Mix(ref low, ref high);
            Mix(ref low, ref high);

            return ((ulong)high << 32) | low;
        }

        private static void Mix(ref uint low, ref uint high)
        {
            high ^= low;
            low = BitOperations.RotateLeft(low, 20) + high;
            high = BitOperations.RotateLeft(high, 9) ^ low;
            low = BitOperations.RotateLeft(low, 27) + high;
            high = BitOperations.RotateLeft(high, 19);
        }

        private static bool HasValidBaseBlock(byte[] data) => data.AsSpan(0, 4).SequenceEqual("regf"u8) && ReadUInt32(data, Checksum) == GetChecksum(data);

        private static uint GetChecksum(byte[] data)
        {
            uint checksum = 0;

            for (var offset = 0; offset < Checksum; offset += sizeof(uint))
            {
                checksum ^= ReadUInt32(data, offset);
            }

            // 0 and 0xFFFFFFFF are not used
            return checksum switch
            {
                0 => 1,
                uint.MaxValue => uint.MaxValue - 1,
                _ => checksum
            };
        }

        private static uint ReadUInt32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset));

        private static void WriteUInt32(byte[] data, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset), value);
    }
}
