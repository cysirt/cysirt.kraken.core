using System.Runtime.InteropServices;
using System.Text;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Winsock Providers": transport providers (layered service providers) and namespace providers
    /// loaded into every process that uses Winsock.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartWinsock : CyDataCollectorAutoStartCategory
    {
        private const string WinSock2 = @"SYSTEM\CurrentControlSet\Services\WinSock2\Parameters";

        // PackedCatalogItem: char LibraryPath[MAX_PATH], followed by WSAPROTOCOL_INFOW with szProtocol (WCHAR[256]) at offset 116
        private const int LibraryPathLength = 260;
        private const int ProtocolNameOffset = LibraryPathLength + 116;
        private const int ProtocolNameLength = 256 * 2;

        public override string Name => "Winsock Providers";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            foreach (var catalog in new[] { "Catalog_Entries", "Catalog_Entries64" })
            {
                CollectProtocols(context, $@"{WinSock2}\Protocol_Catalog9\{catalog}");
                CollectNamespaces(context, $@"{WinSock2}\NameSpace_Catalog5\{catalog}");
            }
        }

        private void CollectProtocols(CyDataCollectorAutoStartContext context, string path)
        {
            using var key = context.Machine.Open(path);

            foreach (var subKeyName in key?.GetSubKeyNames() ?? [])
            {
                using var subKey = key!.OpenSubKey(subKeyName);

                if (subKey?.GetValue("PackedCatalogItem") is not byte[] { Length: >= LibraryPathLength } packedCatalogItem)
                {
                    continue;
                }

                var libraryPath = DecodeAnsi(packedCatalogItem.AsSpan(0, LibraryPathLength)).Trim();

                var protocolName = packedCatalogItem.Length >= ProtocolNameOffset + ProtocolNameLength
                    ? Encoding.Unicode.GetString(packedCatalogItem, ProtocolNameOffset, ProtocolNameLength).Split('\0')[0].Trim()
                    : subKeyName;

                if (libraryPath.Length == 0)
                {
                    continue;
                }

                context.Add(Name, subKey.Path, protocolName.Length > 0 ? protocolName : subKeyName, libraryPath, CyExecutablePath.FromModuleName(libraryPath), true, subKey.LastWriteTime);
            }
        }

        private void CollectNamespaces(CyDataCollectorAutoStartContext context, string path)
        {
            using var key = context.Machine.Open(path);

            foreach (var subKeyName in key?.GetSubKeyNames() ?? [])
            {
                using var subKey = key!.OpenSubKey(subKeyName);

                if (subKey?.GetValue("LibraryPath") is not string libraryPath || libraryPath.Trim().Length == 0)
                {
                    continue;
                }

                var displayString = subKey.GetValue("DisplayString") as string;
                var enabled = subKey.GetValue("Enabled") is not int enabledValue || enabledValue != 0;

                context.Add(Name, subKey.Path, string.IsNullOrWhiteSpace(displayString) ? subKeyName : displayString, libraryPath, CyExecutablePath.FromModuleName(libraryPath), enabled, subKey.LastWriteTime);
            }
        }

        // ANSI code page of the system: Encoding.Default is UTF-8 in .NET, non-ASCII characters would be lost
        private static unsafe string DecodeAnsi(ReadOnlySpan<byte> text)
        {
            var length = text.IndexOf((byte)0);

            fixed (byte* textPtr = text)
            {
                return Marshal.PtrToStringAnsi((nint)textPtr, length >= 0 ? length : text.Length);
            }
        }
    }
}
