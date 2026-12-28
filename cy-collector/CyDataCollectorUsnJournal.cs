using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Wdk.Storage.FileSystem;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Ioctl;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the USN journals of the fixed NTFS volumes.
    /// </summary>
    internal class CyDataCollectorUsnJournal : ICyDataCollector
    {
        private const string DataName = "usn-journal";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            if (!CyPrivileges.IsAdministrator())
            {
                CyLog.Warning($"Collection of {DataName} data failed, administrative permissions required");

                return null;
            }

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<ICyDataUsnJournal>();

            foreach (var item in DriveInfo.GetDrives())
            {
                CyCancellation.ThrowIfRequested();

                if (item.IsReady)
                {
                    if (item.DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase) || item.DriveFormat.Equals("ReFS", StringComparison.OrdinalIgnoreCase))
                    {
                        var resultData = new CyDataUsnJournal()
                        {
                            Format = item.DriveFormat,
                            Label = item.VolumeLabel,
                            Name = item.Name,
                            RootDirectory = item.RootDirectory.FullName,
                            Type = item.DriveType.ToString()
                        };

                        try
                        {
                            using var volume = OpenVolume(item.RootDirectory.FullName);

                            if (volume != null)
                            {
                                var usnJournalData = QueryUsnJournal(volume);

                                if (usnJournalData != null)
                                {
                                    ReadJournalState(resultData, (USN_JOURNAL_DATA)usnJournalData);

                                    var usnJournalEntries = EnumUsnData(volume, (USN_JOURNAL_DATA)usnJournalData);

                                    if (usnJournalEntries != null)
                                    {
                                        // No file objects, they would read all files of the volume
                                        Enrich(volume, usnJournalEntries, coreConfiguration, fileObjects: false);

                                        resultData.Entries = [.. usnJournalEntries];
                                    }

                                    var since = coreConfiguration.UsnJournalDays is { } days ? DateTimeOffset.UtcNow.AddDays(-days) : (DateTimeOffset?)null;
                                    var (usnJournalChanges, oldest, newest, records) = ReadUsnJournal(volume, (USN_JOURNAL_DATA)usnJournalData, since);

                                    // Of all records, also with a period of collection
                                    resultData.OldestChangeTime = oldest?.ToStringIso();
                                    resultData.NewestChangeTime = newest?.ToStringIso();

                                    CyLog.Information($"USN journal of volume \"{resultData.Name}\" covers the changes from \"{resultData.OldestChangeTime}\" to \"{resultData.NewestChangeTime}\" (records: {records}" +
                                                      (since is { } start ? $", collected since \"{start.ToStringIso()}\": {usnJournalChanges?.Length ?? 0})" : ")"));

                                    if (usnJournalChanges != null)
                                    {
                                        Enrich(volume, usnJournalChanges, coreConfiguration,
                                            coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.UsnJournal));

                                        resultData.Changes = [.. usnJournalChanges];
                                    }
                                }
                            }
                        }
                        catch (Exception e) when (e is not OperationCanceledException)
                        {
                            CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
                        }
                        finally
                        {
                            CyCacheUsnJournalDirectory.Clear();
                        }

                        resultCollection.Add(resultData);
                    }
                }
            }

            var container = new CyDataContainer<List<ICyDataUsnJournal>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\")");

            return container;
        }

        private static SafeHandle? OpenVolume(string drive)
        {
            string volumeName = (@"\\.\" + drive).TrimEnd('\\');

            try
            {
                SafeFileHandle volume = PInvoke.CreateFile(volumeName,
                                                           (uint) GENERIC_ACCESS_RIGHTS.GENERIC_READ,
                                                           FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
                                                           null,
                                                           FILE_CREATION_DISPOSITION.OPEN_EXISTING,
                                                           FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS,
                                                           null);

                if (volume.IsInvalid)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                return volume;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Accessing volume \"{volumeName}\" failed (reason: \"{e.ToMessage()}\")");

                return null;
            }
        }

        private static USN_JOURNAL_DATA? QueryUsnJournal(SafeHandle volume)
        {
            int size = Marshal.SizeOf<USN_JOURNAL_DATA>();

            unsafe
            {
                IntPtr buffer = Marshal.AllocHGlobal(size);

                try
                {
                    uint bytesReturned = 0;

                    if (!PInvoke.DeviceIoControl(volume,
                                                 PInvoke.FSCTL_QUERY_USN_JOURNAL,
                                                 ReadOnlySpan<byte>.Empty,
                                                 new Span<byte>((void*)buffer, size),
                                                 out bytesReturned,
                                                 null))
                    {
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    }

                    return Marshal.PtrToStructure<USN_JOURNAL_DATA>(buffer);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Querying USN journal failed (reason: \"{e.ToMessage()}\")");

                    return null;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }

        // A journal that does not start at USN 0 was probably deleted and recreated (e.g. "fsutil usn deletejournal")
        private static void ReadJournalState(CyDataUsnJournal resultData, USN_JOURNAL_DATA usnJournalData)
        {
            resultData.JournalId = usnJournalData.UsnJournalID;
            resultData.JournalCreationTime = GetJournalCreationTime(usnJournalData.UsnJournalID)?.ToStringIso();
            resultData.FirstUsn = usnJournalData.FirstUsn;
            resultData.NextUsn = usnJournalData.NextUsn;
            resultData.LowestValidUsn = usnJournalData.LowestValidUsn;
            resultData.MaximumSize = usnJournalData.MaximumSize;

            if (usnJournalData.LowestValidUsn > 0)
            {
                CyLog.Warning($"USN journal of volume \"{resultData.Name}\" does not start at USN 0, it was probably deleted and recreated, earlier changes are lost (lowest valid USN: {usnJournalData.LowestValidUsn}, created: \"{resultData.JournalCreationTime}\")");
            }
            else
            {
                CyLog.Information($"USN journal of volume \"{resultData.Name}\" (created: \"{resultData.JournalCreationTime}\", maximum size: {usnJournalData.MaximumSize} bytes)");
            }
        }

        // The journal id is the FILETIME of its creation; null if not plausible
        private static DateTimeOffset? GetJournalCreationTime(ulong journalId)
        {
            if (journalId == 0 || journalId > long.MaxValue)
            {
                return null;
            }

            try
            {
                var creationTime = new DateTimeOffset(DateTime.FromFileTimeUtc((long)journalId));

                return creationTime.Year >= 1990 && creationTime <= DateTimeOffset.UtcNow.AddDays(1) ? creationTime : null;
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        private static CyDataUsnJournalEntry[]? EnumUsnData(SafeHandle volume, USN_JOURNAL_DATA usnJournalData)
        {
            var enumUsnData = new MFT_ENUM_DATA
            {
                StartFileReferenceNumber = 0,

                // Not the lowest valid USN: files not changed since the journal was created would be missing
                LowUsn = 0,
                HighUsn = usnJournalData.NextUsn,
                MinMajorVersion = usnJournalData.MinSupportedMajorVersion,
                MaxMajorVersion = usnJournalData.MaxSupportedMajorVersion
            };

            byte[] buffer = new byte[64 * 1024];

            var resultCollection = new List<CyDataUsnJournalEntry>();

            while (true)
            {
                CyCancellation.ThrowIfRequested();

                unsafe
                {
                    fixed (byte* bufferPtr = buffer)
                    {
                        uint bytesReturned = 0;

                        if (!PInvoke.DeviceIoControl(volume,
                                                     PInvoke.FSCTL_ENUM_USN_DATA,
                                                     new ReadOnlySpan<byte>(&enumUsnData, Marshal.SizeOf<MFT_ENUM_DATA>()),
                                                     new Span<byte>(bufferPtr, buffer.Length),
                                                     out bytesReturned,
                                                     null))
                        {
                            if (Marshal.GetLastPInvokeError() != (int)WIN32_ERROR.ERROR_HANDLE_EOF)
                            {
                                CyLog.Warning($"Enumerating USN data failed (reason: \"{new Win32Exception(Marshal.GetLastWin32Error()).ToMessage()}\")");
                            }

                            break;
                        }

                        if (bytesReturned <= sizeof(long))
                        {
                            break;
                        }

                        enumUsnData.StartFileReferenceNumber = BitConverter.ToUInt64(buffer, 0);

                        var usnRecords = ParseUsnRecords((IntPtr)bufferPtr, (int)bytesReturned);

                        if (usnRecords != null)
                        {
                            resultCollection.AddRange(usnRecords);
                        }
                    }
                }
            }

            return resultCollection.Count > 0 ? [.. resultCollection] : null;
        }

        // Changes since the start of the period (all if null), oldest, newest and number of all records; records without time
        // stamp (version 4, range tracking) belong to the record before them
        private static (CyDataUsnJournalEntry[]? Changes, DateTimeOffset? Oldest, DateTimeOffset? Newest, int Records) ReadUsnJournal(SafeHandle volume, USN_JOURNAL_DATA usnJournalData, DateTimeOffset? since)
        {
            var minimumFileTime = since?.UtcDateTime.ToFileTimeUtc() ?? 0;
            long oldest = 0;
            long newest = 0;
            var records = 0;
            var previousCollected = true;

            var readUsnJournalData = new READ_USN_JOURNAL_DATA
            {
                StartUsn = usnJournalData.FirstUsn,
                ReasonMask = ~0u,
                ReturnOnlyOnClose = 0,
                Timeout = 0,
                BytesToWaitFor = 0,
                UsnJournalID = usnJournalData.UsnJournalID,
                MinMajorVersion = usnJournalData.MinSupportedMajorVersion,
                MaxMajorVersion = usnJournalData.MaxSupportedMajorVersion
            };

            byte[] buffer = new byte[64 * 1024];

            var resultCollection = new List<CyDataUsnJournalEntry>();

            while (true)
            {
                CyCancellation.ThrowIfRequested();

                unsafe
                {
                    fixed (byte* bufferPtr = buffer)
                    {
                        uint bytesReturned = 0;

                        if (!PInvoke.DeviceIoControl(volume,
                                                     PInvoke.FSCTL_READ_USN_JOURNAL,
                                                     new ReadOnlySpan<byte>(&readUsnJournalData, Marshal.SizeOf<READ_USN_JOURNAL_DATA>()),
                                                     new Span<byte>(bufferPtr, buffer.Length),
                                                     out bytesReturned,
                                                     null))
                        {
                            if (Marshal.GetLastPInvokeError() != (int)WIN32_ERROR.ERROR_HANDLE_EOF)
                            {
                                CyLog.Warning($"Reading USN journal failed (reason: \"{new Win32Exception(Marshal.GetLastWin32Error()).ToMessage()}\")");
                            }

                            break;
                        }

                        if (bytesReturned <= sizeof(long))
                        {
                            break;
                        }

                        readUsnJournalData.StartUsn = BitConverter.ToInt64(buffer, 0);

                        var usnRecords = ParseUsnRecords((IntPtr)bufferPtr, (int)bytesReturned);

                        foreach (var usnRecord in usnRecords ?? [])
                        {
                            CyCancellation.ThrowIfRequested();

                            if (usnRecord.FileTime > 0)
                            {
                                // USN order is the order of time
                                oldest = oldest == 0 ? usnRecord.FileTime : oldest;
                                newest = usnRecord.FileTime;
                                records++;

                                previousCollected = usnRecord.FileTime >= minimumFileTime;
                            }

                            if (previousCollected)
                            {
                                resultCollection.Add(usnRecord);
                            }
                        }
                    }
                }
            }

            static DateTimeOffset? ToTime(long fileTime) => fileTime > 0 ? new DateTimeOffset(DateTime.FromFileTimeUtc(fileTime)) : null;

            return (resultCollection.Count > 0 ? [.. resultCollection] : null, ToTime(oldest), ToTime(newest), records);
        }

        private static void Enrich(SafeHandle volume, CyDataUsnJournalEntry[] usnJournalEntries, ICyCoreConfiguration coreConfiguration, bool fileObjects)
        {
            foreach (var item in usnJournalEntries)
            {
                CyCancellation.ThrowIfRequested();

                var fileName = Enrich(volume, item.FileReferenceNumberParent);

                if (fileName != null)
                {
                    fileName += "\\" + item.Name;

                    item.FileName = fileName;

                    if (fileObjects && !item.IsDirectory)
                    {
                        item.FileObject = CyDataCollectorFileSystemObject.Collect(fileName, coreConfiguration);
                    }
                }
            }
        }

        private static string? Enrich(SafeHandle volume, ulong fileReferenceNumber)
        {
            var parts = new Stack<string>();

            ulong current = fileReferenceNumber;

            while (true)
            {
                CyCancellation.ThrowIfRequested();

                if (CyCacheUsnJournalDirectory.TryGetValue(current, out CyCacheUsnJournalDirectoryEntry? entry))
                {
                    if (entry.FileName != null)
                    {
                        parts.Push(entry.FileName);
                    }

                    if (entry.FileReferenceNumber == entry.FileReferenceNumberParent)
                    {
                        break;
                    }

                    current = entry.FileReferenceNumberParent;
                }
                else
                {
                    // Not in the journal: resolved by file reference number, cached also if unresolved
                    var fileName = ResolveFileName(volume, current) ?? $"[Unknown:{current}]";

                    CyCacheUsnJournalDirectory.AddOrUpdate(current, new CyCacheUsnJournalDirectoryEntry()
                    {
                        FileName = fileName,
                        FileReferenceNumber = current,
                        FileReferenceNumberParent = current
                    });

                    parts.Push(fileName);

                    break;
                }
            }

            return parts.Count > 0 ? Path.Combine([.. parts]) : null;
        }

        private static string? ResolveFileName(SafeHandle volume, ulong fileReferenceNumber)
        {
            var fileIdDescriptor = new FILE_ID_DESCRIPTOR
            {
                dwSize = (uint)Marshal.SizeOf<FILE_ID_DESCRIPTOR>(),
                Type = FILE_ID_TYPE.FileIdType
            };

            fileIdDescriptor.Anonymous.FileId = unchecked((long)fileReferenceNumber);

            try
            {
                // Hint for the volume of the file id
                if (!volume.IsInvalid)
                {
                    using SafeFileHandle file = PInvoke.OpenFileById(volume,
                                                                     in fileIdDescriptor,
                                                                     (uint)FILE_ACCESS_RIGHTS.FILE_READ_ATTRIBUTES,
                                                                     FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
                                                                     null,
                                                                     FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS);

                    if (!file.IsInvalid)
                    {
                        uint length = PInvoke.GetFinalPathNameByHandle(file,
                                                                       Span<char>.Empty,
                                                                       GETFINALPATHNAMEBYHANDLE_FLAGS.FILE_NAME_NORMALIZED | GETFINALPATHNAMEBYHANDLE_FLAGS.VOLUME_NAME_DOS);
                        if (length != 0)
                        {
                            var buffer = new char[checked((int)length)];

                            length = PInvoke.GetFinalPathNameByHandle(file,
                                                                      buffer,
                                                                      GETFINALPATHNAMEBYHANDLE_FLAGS.FILE_NAME_NORMALIZED | GETFINALPATHNAMEBYHANDLE_FLAGS.VOLUME_NAME_DOS);
                            if (length != 0)
                            {
                                var result = new string(buffer, 0, (int)length);

                                return result.StartsWith(@"\\?\") ? result.Substring(4) : result;
                            }
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Resolving file name for file reference number {fileReferenceNumber} failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static CyDataUsnJournalEntry[]? ParseUsnRecords(IntPtr buffer, int bytesReturned)
        {
            int offset = sizeof(long);

            var resultCollection = new List<CyDataUsnJournalEntry>();

            try
            {
                while (offset < bytesReturned)
                {
                    var usnRecordCommonHeader = Marshal.PtrToStructure<USN_RECORD_COMMON_HEADER>(buffer + offset);

                    if (usnRecordCommonHeader.RecordLength == 0)
                    {
                        throw new InvalidDataException("Invalid USN record length");
                    }

                    switch (usnRecordCommonHeader.MajorVersion)
                    {
                        case 2:
                        {
                            var usnRecord = Marshal.PtrToStructure<USN_RECORD_V2>(buffer + offset);

                            var result = new CyDataUsnJournalEntry()
                            {
                                ChangeReason = GetChangeReason(usnRecord.Reason),
                                FileAttributes = GetFileAttributes((FileAttributes)usnRecord.FileAttributes),
                                FileReferenceNumber = usnRecord.FileReferenceNumber,
                                FileReferenceNumberParent = usnRecord.ParentFileReferenceNumber,
                                IsDirectory = (usnRecord.FileAttributes & (uint)FileAttributes.Directory) != 0,
                                Name = Marshal.PtrToStringUni(buffer + offset + usnRecord.FileNameOffset, usnRecord.FileNameLength / 2) ?? null,
                                SecurityId = usnRecord.SecurityId,
                                SourceInfo = GetSourceInfo(usnRecord.SourceInfo),
                                TimeStamp = DateTime.FromFileTimeUtc(usnRecord.TimeStamp).ToStringIso(),
                                FileTime = usnRecord.TimeStamp,
                                Usn = usnRecord.Usn,
                                Version = usnRecordCommonHeader.MajorVersion
                            };

                            CacheEntry(result);

                            resultCollection.Add(result);

                            offset += (int)usnRecordCommonHeader.RecordLength;

                            break;
                        }
                        case 3:
                        {
                            var usnRecord = Marshal.PtrToStructure<USN_RECORD_V3>(buffer + offset);

                            var result = new CyDataUsnJournalEntry()
                            {
                                ChangeReason = GetChangeReason(usnRecord.Reason),
                                FileAttributes = GetFileAttributes((FileAttributes)usnRecord.FileAttributes),
                                FileReferenceNumber = BitConverter.ToUInt64(usnRecord.FileReferenceNumber.Identifier.AsSpan().ToArray(), 0),
                                FileReferenceNumberParent = BitConverter.ToUInt64(usnRecord.ParentFileReferenceNumber.Identifier.AsSpan().ToArray(), 0),
                                IsDirectory = (usnRecord.FileAttributes & (uint)FileAttributes.Directory) != 0,
                                Name = Marshal.PtrToStringUni(buffer + offset + usnRecord.FileNameOffset, usnRecord.FileNameLength / 2) ?? null,
                                SecurityId = usnRecord.SecurityId,
                                SourceInfo = GetSourceInfo(usnRecord.SourceInfo),
                                TimeStamp = DateTime.FromFileTimeUtc(usnRecord.TimeStamp).ToStringIso(),
                                FileTime = usnRecord.TimeStamp,
                                Usn = usnRecord.Usn,
                                Version = usnRecordCommonHeader.MajorVersion
                            };

                            CacheEntry(result);

                            resultCollection.Add(result);

                            offset += (int)usnRecordCommonHeader.RecordLength;

                            break;
                        }
                        case 4:
                        {
                            var usnRecord = Marshal.PtrToStructure<USN_RECORD_V4>(buffer + offset);

                            var result = new CyDataUsnJournalEntry()
                            {
                                ChangeReason = GetChangeReason(usnRecord.Reason),
                                FileReferenceNumber = BitConverter.ToUInt64(usnRecord.FileReferenceNumber.Identifier.AsSpan().ToArray(), 0),
                                FileReferenceNumberParent = BitConverter.ToUInt64(usnRecord.ParentFileReferenceNumber.Identifier.AsSpan().ToArray(), 0),
                                SourceInfo = GetSourceInfo((uint)usnRecord.SourceInfo),
                                Usn = usnRecord.Usn,
                                Version = usnRecordCommonHeader.MajorVersion
                            };

                            // TODO: Extent parsing

                            CacheEntry(result);

                            resultCollection.Add(result);

                            offset += (int)usnRecordCommonHeader.RecordLength;

                            break;
                        }
                        default:
                        {
                            throw new InvalidDataException($"Unknown USN record format (version: {usnRecordCommonHeader.MajorVersion})");
                        }
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Parsing of USN record failed (reason: \"{e.ToMessage()}\")");
            }

            return resultCollection.Count > 0 ? [.. resultCollection] : null;
        }

        private static void CacheEntry(CyDataUsnJournalEntry usnJournalEntry)
        {
            if (usnJournalEntry.IsDirectory &&
                usnJournalEntry.Name != null &&
                !CyCacheUsnJournalDirectory.ContainsKey(usnJournalEntry.FileReferenceNumber))
            {
                var cacheEntry = new CyCacheUsnJournalDirectoryEntry()
                {
                    FileName = usnJournalEntry.Name,
                    FileReferenceNumber = usnJournalEntry.FileReferenceNumber,
                    FileReferenceNumberParent = usnJournalEntry.FileReferenceNumberParent
                };

                CyCacheUsnJournalDirectory.AddOrUpdate(usnJournalEntry.FileReferenceNumber, cacheEntry);
            }
        }

        private static string[]? GetChangeReason(uint changeReason)
        {
            if (changeReason == 0)
            {
                return null;
            }

            var resultCollection = new List<string>();

            if ((changeReason & PInvoke.USN_REASON_DATA_OVERWRITE) != 0)
            {
                resultCollection.Add("DataOverwrite");
            }
            if ((changeReason & PInvoke.USN_REASON_DATA_EXTEND) != 0)
            {
                resultCollection.Add("DataExtend");
            }
            if ((changeReason & PInvoke.USN_REASON_DATA_TRUNCATION) != 0)
            {
                resultCollection.Add("DataTruncation");
            }
            if ((changeReason & PInvoke.USN_REASON_NAMED_DATA_OVERWRITE) != 0)
            {
                resultCollection.Add("NamedDataOverwrite");
            }
            if ((changeReason & PInvoke.USN_REASON_NAMED_DATA_EXTEND) != 0)
            {
                resultCollection.Add("NamedDataExtend");
            }
            if ((changeReason & PInvoke.USN_REASON_NAMED_DATA_TRUNCATION) != 0)
            {
                resultCollection.Add("NamedDataTruncation");
            }
            if ((changeReason & PInvoke.USN_REASON_FILE_CREATE) != 0)
            {
                resultCollection.Add("FileCreate");
            }
            if ((changeReason & PInvoke.USN_REASON_FILE_DELETE) != 0)
            {
                resultCollection.Add("FileDelete");
            }
            if ((changeReason & PInvoke.USN_REASON_EA_CHANGE) != 0)
            {
                resultCollection.Add("EaChange");
            }
            if ((changeReason & PInvoke.USN_REASON_SECURITY_CHANGE) != 0)
            {
                resultCollection.Add("SecurityChange");
            }
            if ((changeReason & PInvoke.USN_REASON_RENAME_OLD_NAME) != 0)
            {
                resultCollection.Add("RenameOldName");
            }
            if ((changeReason & PInvoke.USN_REASON_RENAME_NEW_NAME) != 0)
            {
                resultCollection.Add("RenameNewName");
            }
            if ((changeReason & PInvoke.USN_REASON_INDEXABLE_CHANGE) != 0)
            {
                resultCollection.Add("IndexableChange");
            }
            if ((changeReason & PInvoke.USN_REASON_BASIC_INFO_CHANGE) != 0)
            {
                resultCollection.Add("BasicInfoChange");
            }
            if ((changeReason & PInvoke.USN_REASON_HARD_LINK_CHANGE) != 0)
            {
                resultCollection.Add("HardLinkChange");
            }
            if ((changeReason & PInvoke.USN_REASON_COMPRESSION_CHANGE) != 0)
            {
                resultCollection.Add("CompressionChange");
            }
            if ((changeReason & PInvoke.USN_REASON_ENCRYPTION_CHANGE) != 0)
            {
                resultCollection.Add("EncryptionChange");
            }
            if ((changeReason & PInvoke.USN_REASON_OBJECT_ID_CHANGE) != 0)
            {
                resultCollection.Add("ObjectIdChange");
            }
            if ((changeReason & PInvoke.USN_REASON_REPARSE_POINT_CHANGE) != 0)
            {
                resultCollection.Add("ReparsePointChange");
            }
            if ((changeReason & PInvoke.USN_REASON_STREAM_CHANGE) != 0)
            {
                resultCollection.Add("StreamChange");
            }
            if ((changeReason & PInvoke.USN_REASON_CLOSE) != 0)
            {
                resultCollection.Add("Close");
            }
            if ((changeReason & PInvoke.USN_REASON_INTEGRITY_CHANGE) != 0)
            {
                resultCollection.Add("IntegrityChange");
            }
            if ((changeReason & PInvoke.USN_REASON_DESIRED_STORAGE_CLASS_CHANGE) != 0)
            {
                resultCollection.Add("DesiredStorageClassChange");
            }
            // USN_REASON_RESIZE_ON_WRITE
            if ((changeReason & 0x02000000) != 0)
            {
                resultCollection.Add("ResizeOnWrite");
            }
            // USN_REASON_BLOCK_TRUNCATION
            if ((changeReason & 0x04000000) != 0)
            {
                resultCollection.Add("BlockTruncation");
            }

            return resultCollection.Count > 0 ? [.. resultCollection] : null;
        }

        private static string[]? GetFileAttributes(FileAttributes fileAttributes)
        {
            var resultCollection = new List<string>();

            if ((fileAttributes & FileAttributes.ReadOnly) != 0)
            {
                resultCollection.Add("ReadOnly");
            }
            if ((fileAttributes & FileAttributes.Hidden) != 0)
            {
                resultCollection.Add("Hidden");
            }
            if ((fileAttributes & FileAttributes.System) != 0)
            {
                resultCollection.Add("System");
            }
            if ((fileAttributes & FileAttributes.Directory) != 0)
            {
                resultCollection.Add("Directory");
            }
            if ((fileAttributes & FileAttributes.Archive) != 0)
            {
                resultCollection.Add("Archive");
            }
            if ((fileAttributes & FileAttributes.Device) != 0)
            {
                resultCollection.Add("Device");
            }
            if ((fileAttributes & FileAttributes.Normal) != 0)
            {
                resultCollection.Add("Normal");
            }
            if ((fileAttributes & FileAttributes.Temporary) != 0)
            {
                resultCollection.Add("Temporary");
            }
            if ((fileAttributes & FileAttributes.SparseFile) != 0)
            {
                resultCollection.Add("SparseFile");
            }
            if ((fileAttributes & FileAttributes.ReparsePoint) != 0)
            {
                resultCollection.Add("ReparsePoint");
            }
            if ((fileAttributes & FileAttributes.Compressed) != 0)
            {
                resultCollection.Add("Compressed");
            }
            if ((fileAttributes & FileAttributes.Offline) != 0)
            {
                resultCollection.Add("Offline");
            }
            if ((fileAttributes & FileAttributes.NotContentIndexed) != 0)
            {
                resultCollection.Add("NotContentIndexed");
            }
            if ((fileAttributes & FileAttributes.Encrypted) != 0)
            {
                resultCollection.Add("Encrypted");
            }
            // FILE_ATTRIBUTE_NO_SCRUB_DATA
            if ((fileAttributes & (FileAttributes)0x00010000) != 0)
            {
                resultCollection.Add("NoScubData");
            }
            // FILE_ATTRIBUTE_EA
            if ((fileAttributes & (FileAttributes)0x00020000) != 0)
            {
                resultCollection.Add("Ea");
            }
            // FILE_ATTRIBUTE_PINNED
            if ((fileAttributes & (FileAttributes)0x00040000) != 0)
            {
                resultCollection.Add("Pinned");
            }
            // FILE_ATTRIBUTE_UNPINNED
            if ((fileAttributes & (FileAttributes)0x00080000) != 0)
            {
                resultCollection.Add("Unpinned");
            }
            // FILE_ATTRIBUTE_RECALL_ON_OPEN
            if ((fileAttributes & (FileAttributes)0x00100000) != 0)
            {
                resultCollection.Add("RecallOnOpen");
            }
            // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS
            if ((fileAttributes & (FileAttributes)0x00400000) != 0)
            {
                resultCollection.Add("RecallOnDataAccess");
            }
            // FILE_ATTRIBUTE_STRICTLY_SEQUENTIAL
            if ((fileAttributes & (FileAttributes)0x02000000) != 0)
            {
                resultCollection.Add("StrictlySequential");
            }

            return resultCollection.Count > 0 ? [.. resultCollection] : null;
        }

        private static string[]? GetSourceInfo(uint sourceInfo)
        {
            var resultCollection = new List<string>();

            if ((sourceInfo & (uint) USN_SOURCE_INFO_ID.USN_SOURCE_AUXILIARY_DATA) != 0)
            {
                resultCollection.Add("AuxiliaryData");
            }
            if ((sourceInfo & (uint) USN_SOURCE_INFO_ID.USN_SOURCE_DATA_MANAGEMENT) != 0)
            {
                resultCollection.Add("DataManagement");
            }
            if ((sourceInfo & (uint) USN_SOURCE_INFO_ID.USN_SOURCE_REPLICATION_MANAGEMENT) != 0)
            {
                resultCollection.Add("ReplicationManagement");
            }
            // USN_SOURCE_CLIENT_REPLICATION_MANAGEMENT
            if ((sourceInfo & 0x00000008) != 0)
            {
                resultCollection.Add("ClientReplicationManagement");
            }

            return resultCollection.Count > 0 ? [.. resultCollection] : null;
        }
    }
}
