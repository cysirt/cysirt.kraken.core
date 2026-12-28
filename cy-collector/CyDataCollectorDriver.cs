using System.Diagnostics;
using Windows.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the loaded kernel drivers with their file data.
    /// </summary>
    internal class CyDataCollectorDriver : ICyDataCollector
    {
        private const string DataName = "driver";

        public string Name => DataName;

        public ICyDataContainer? Collect(ICyCoreConfiguration coreConfiguration)
        {
            CyLog.Information($"Collecting {DataName} data");

            var timer = Stopwatch.StartNew();

            var resultCollection = new List<ICyDataDriver>();

            try
            {
                var drivers = EnumDeviceDrivers();

                if (drivers != null && drivers.Length > 0)
                {
                    foreach (var item in drivers)
                    {
                        CyCancellation.ThrowIfRequested();

                        var fileNameNative = GetDeviceDriverFileName(item);

                        if (fileNameNative == null)
                        {
                            CyLog.Warning($"Resolution of {DataName} file name for base \"0x{item.ToInt64():X}\" failed");

                            continue;
                        }

                        // Native kernel paths, e.g. "\SystemRoot\System32\drivers\x.sys", "\??\C:\...", "\Windows\..."
                        var fileNameWin32 = CyExecutablePath.FromModuleName(fileNameNative) ?? fileNameNative;

                        var resultData = new CyDataDriver
                        {
                            FileNameNative = fileNameNative,
                            FileName = fileNameWin32,
                            FileObject = coreConfiguration.HasFileObjects(ICyCoreConfiguration.CollectOption.Driver)
                                ? CyDataCollectorFileSystemObject.Collect(fileNameWin32, coreConfiguration)
                                : null
                        };

                        resultCollection.Add(resultData);
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of {DataName} data failed (reason: \"{e.ToMessage()}\")");
            }

            var container = new CyDataContainer<List<ICyDataDriver>>
            {
                Name = DataName,
                Data = resultCollection.Count > 0 ? resultCollection : null
            };

            timer.Stop();

            CyLog.Information($"Collection of {DataName} data completed (duration: \"{timer.ToDuration()}\")");

            return container;
        }

        private static unsafe nint[]? EnumDeviceDrivers()
        {
            uint needed = 0;

            if (!PInvoke.EnumDeviceDrivers(null, 0, &needed) || needed == 0)
            {
                return null;
            }

            uint size = (uint)IntPtr.Size;

            uint count = needed / size;

            if (count == 0)
            {
                return null;
            }

            var imageBase = new nint[count];

            fixed (nint* imageBasePtr = imageBase)
            {
                uint filled = 0;

                uint imageBaseSize = (uint)(imageBase.Length * (nint)IntPtr.Size);

                if (!PInvoke.EnumDeviceDrivers((void**)imageBasePtr, imageBaseSize, &filled) || filled == 0)
                {
                    return null;
                }

                uint actualCount = filled / size;

                if (actualCount < count)
                {
                    Array.Resize(ref imageBase, (int)actualCount);
                }
            }

            return imageBase;
        }

        private static unsafe string? GetDeviceDriverFileName(nint imageBase)
        {
            Span<char> buffer = new char[1024];

            fixed (char* bufferPtr = buffer)
            {
                uint length = PInvoke.GetDeviceDriverFileName((void*)imageBase, bufferPtr, (uint)buffer.Length);

                return length != 0 ? new string(bufferPtr, 0, (int)length) : null;
            }
        }
    }
}
