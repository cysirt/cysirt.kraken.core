using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// File access for the collection: files are read without changing them, their time stamps as found before.
    /// </summary>
    internal static class CyFileForensic
    {
        /// <summary>
        /// UTC time stamps of a file.
        /// </summary>
        public readonly record struct FileTimes(DateTime CreationTime, DateTime LastAccessTime, DateTime LastWriteTime);

        // As found before the collection read the file for the first time
        private static readonly ConcurrentDictionary<string, FileTimes> Times = new(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, bool> NetworkDrives = new(StringComparer.OrdinalIgnoreCase);

        // "\Device\HarddiskVolume3" to "C:"
        private static Lazy<IReadOnlyList<(string Device, string Drive)>> DosDevices = new(ReadDosDevices);

        /// <summary>
        /// Forgets the time stamps, network drives and devices, for another collection in the same process (e.g. the UI).
        /// </summary>
        public static void Clear()
        {
            Times.Clear();
            NetworkDrives.Clear();
            DosDevices = new(ReadDosDevices);
        }

        /// <summary>
        /// Gets the time stamps of a file as they were before the collection read it for the first time.
        /// </summary>
        /// <returns>For a missing file the default of <see cref="FileInfo"/> (1601-01-01).</returns>
        public static FileTimes GetTimes(string fileName)
        {
            if (Times.TryGetValue(fileName, out var times))
            {
                return times;
            }

            var fileInfo = new FileInfo(fileName);

            times = new FileTimes(fileInfo.CreationTimeUtc, fileInfo.LastAccessTimeUtc, fileInfo.LastWriteTimeUtc);

            // A missing file may be created later
            return fileInfo.Exists ? Times.GetOrAdd(fileName, times) : times;
        }

        /// <summary>
        /// Opens a file for reading, also files in use and, with SeBackupPrivilege, regardless of their permissions.
        /// Records the time stamps first (<see cref="GetTimes"/>).
        /// </summary>
        /// <remarks>
        /// Reads through the stream do not update the last access time, if write attribute access is granted (not e.g. for
        /// files owned by TrustedInstaller). Real-time antivirus can still update it when the file is opened (seen with
        /// Microsoft Defender for executables with Mark of the Web).
        /// </remarks>
        /// <exception cref="IOException">The file cannot be opened.</exception>
        public static FileStream OpenRead(string fileName)
        {
            GetTimes(fileName);

            // Only to switch off last access updates: nothing is written, the USN journal stays untouched
            var handle = CreateFile(fileName, (uint)GENERIC_ACCESS_RIGHTS.GENERIC_READ | (uint)FILE_ACCESS_RIGHTS.FILE_WRITE_ATTRIBUTES);

            if (!handle.IsInvalid)
            {
                PreventLastAccessUpdate(handle);
            }
            else if (Marshal.GetLastPInvokeError() == (int)WIN32_ERROR.ERROR_ACCESS_DENIED)
            {
                handle.Dispose();
                handle = CreateFile(fileName, (uint)GENERIC_ACCESS_RIGHTS.GENERIC_READ);
            }

            if (handle.IsInvalid)
            {
                var error = Marshal.GetLastPInvokeError();

                handle.Dispose();

                throw new IOException($"Opening file \"{fileName}\" failed: {new Win32Exception(error).ToMessage()}", error);
            }

            return new FileStream(handle, FileAccess.Read);
        }

        private static SafeFileHandle CreateFile(string fileName, uint access)
        {
            return PInvoke.CreateFile(fileName,
                                      access,
                                      FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
                                      null,
                                      FILE_CREATION_DISPOSITION.OPEN_EXISTING,
                                      FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS,
                                      null);
        }

        // 0xFFFFFFFF/0xFFFFFFFF: operations through this handle do not update the last access time
        private static void PreventLastAccessUpdate(SafeFileHandle handle)
        {
            var noUpdate = new System.Runtime.InteropServices.ComTypes.FILETIME { dwLowDateTime = -1, dwHighDateTime = -1 };

            PInvoke.SetFileTime(handle, null, noUpdate, null);
        }

        /// <summary>
        /// Full path without "." and ".." parts, so different spellings of a path share one cache entry.
        /// </summary>
        public static string NormalizePath(string fileName)
        {
            try
            {
                return Path.GetFullPath(fileName.Trim());
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return fileName;
            }
        }

        /// <summary>
        /// UNC path or path on a network drive: accessing it contacts the server, which could capture the credentials of the
        /// collecting user.
        /// </summary>
        public static bool IsNetworkPath(string fileName)
        {
            if (fileName.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (fileName.StartsWith(@"\\?\", StringComparison.Ordinal) || fileName.StartsWith(@"\\.\", StringComparison.Ordinal))
            {
                fileName = fileName[4..];
            }
            else if (fileName.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return true;
            }

            if (fileName.Length < 2 || fileName[1] != ':' || !char.IsAsciiLetter(fileName[0]))
            {
                return false;
            }

            return NetworkDrives.GetOrAdd(fileName[..1], static drive =>
            {
                try
                {
                    return new DriveInfo(drive).DriveType == DriveType.Network;
                }
                catch (ArgumentException)
                {
                    return false;
                }
            });
        }

        /// <summary>
        /// Converts kernel and device paths ("\??\C:\...", "\SystemRoot\...", "\Device\HarddiskVolume3\...") to Win32 paths.
        /// </summary>
        public static string FromNativePath(string fileName)
        {
            if (fileName.StartsWith(@"\??\", StringComparison.Ordinal))
            {
                return fileName[4..];
            }

            if (fileName.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), fileName[@"\SystemRoot\".Length..]);
            }

            if (fileName.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var (device, drive) in DosDevices.Value)
                {
                    if (fileName.StartsWith(device + @"\", StringComparison.OrdinalIgnoreCase))
                    {
                        return drive + fileName[device.Length..];
                    }
                }
            }

            return fileName;
        }

        private static List<(string Device, string Drive)> ReadDosDevices()
        {
            var devices = new List<(string Device, string Drive)>();
            Span<char> target = stackalloc char[1024];

            for (var letter = 'A'; letter <= 'Z'; letter++)
            {
                var drive = $"{letter}:";

                // Several targets separated by null characters, the first is the current one
                var length = PInvoke.QueryDosDevice(drive, target);

                if (length > 0 && target[..(int)length].IndexOf('\0') is > 0 and var end)
                {
                    devices.Add((new string(target[..end]), drive));
                }
            }

            return devices;
        }

        /// <summary>
        /// Checks for the "MZ" and "PE\0\0" signatures, false if the file cannot be read.
        /// </summary>
        public static bool IsPortableExecutable(string fileName)
        {
            try
            {
                using var stream = OpenRead(fileName);
                using var reader = new BinaryReader(stream);

                // Offset of the PE header at 0x3C
                if (stream.Length < 0x40 || reader.ReadUInt16() != 0x5A4D)
                {
                    return false;
                }

                stream.Position = 0x3C;
                var peHeaderOffset = reader.ReadUInt32();

                if (peHeaderOffset > stream.Length - 4)
                {
                    return false;
                }

                stream.Position = peHeaderOffset;

                return reader.ReadUInt32() == 0x00004550;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return false;
            }
        }
    }
}
