using System.Runtime.InteropServices;
using Lnk;
using Lnk.ExtraData;
using Windows.Win32;
using Windows.Win32.System.ApplicationInstallationAndServicing;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Resolves the target path of shell link (.lnk) files by parsing them, without the Windows shell.
    /// </summary>
    internal static partial class CyLnkResolver
    {
        // In registry format, e.g. "{00000000-0000-0000-0000-000000000000}"
        private const int GuidChars = 38;

        // MAX_FEATURE_CHARS
        private const int MaxFeatureChars = 38;

        // Header size followed by the shell link CLSID {00021401-0000-0000-C000-000000000046}
        private static ReadOnlySpan<byte> Signature =>
        [
            0x4C, 0x00, 0x00, 0x00,
            0x01, 0x14, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0xC0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46
        ];

        /// <summary>
        /// Checks the signature, independent of the file extension.
        /// </summary>
        public static bool IsShellLink(string fileName)
        {
            Span<byte> header = stackalloc byte[Signature.Length];

            using var stream = CyFileForensic.OpenRead(fileName);

            return stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length && header.SequenceEqual(Signature);
        }

        /// <summary>
        /// Gets the target path in the order the shell uses the link data: Windows Installer target, environment variable
        /// path, local path, network path, relative path.
        /// </summary>
        /// <param name="variables">Variables of the user the link belongs to, null for the collecting process.</param>
        /// <returns>Null without file system target (e.g. shell namespace items only).</returns>
        public static string? GetTargetPath(string fileName, IReadOnlyDictionary<string, string>? variables = null)
        {
            var lnkFile = Load(fileName);
            var dataFlags = lnkFile.Header.DataFlags;

            if (dataFlags.HasFlag(Header.DataFlag.HasDarwinId))
            {
                var msiTargetPath = GetMsiTargetPath(lnkFile);

                if (msiTargetPath != null)
                {
                    return msiTargetPath;
                }
            }

            if (dataFlags.HasFlag(Header.DataFlag.HasExpString))
            {
                var block = lnkFile.ExtraBlocks?.OfType<EnvironmentVariableDataBlock>().FirstOrDefault();
                var path = NullIfEmpty(block?.EnvironmentVariablesUnicode) ?? NullIfEmpty(block?.EnvironmentVariablesAscii);

                if (path != null)
                {
                    return CyExecutablePath.ExpandEnvironmentVariables(path, variables);
                }
            }

            if (NullIfEmpty(lnkFile.LocalPath) is { } localPath)
            {
                return Concat(localPath, lnkFile.CommonPath);
            }

            if (NullIfEmpty(lnkFile.NetworkShareInfo?.NetworkShareName) is { } networkShareName)
            {
                return Concat(networkShareName, lnkFile.CommonPath);
            }

            if (NullIfEmpty(lnkFile.RelativePath) is { } relativePath)
            {
                return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(fileName)) ?? string.Empty, relativePath));
            }

            return null;
        }

        // Only queries the installation state, never triggers an installation or repair
        private static unsafe string? GetMsiTargetPath(LnkFile lnkFile)
        {
            var block = lnkFile.ExtraBlocks?.OfType<DarwinDataBlock>().FirstOrDefault();

            if (block == null)
            {
                return null;
            }

            string? productCode = null;
            string? componentCode = null;

            var descriptor = NullIfEmpty(block.ApplicationIdentifierUnicode) ?? NullIfEmpty(block.ApplicationIdentifierAscii);

            if (descriptor != null)
            {
                char* product = stackalloc char[GuidChars + 1];
                char* feature = stackalloc char[MaxFeatureChars + 1];
                char* component = stackalloc char[GuidChars + 1];

                product[0] = feature[0] = component[0] = '\0';

                if (MsiDecomposeDescriptor(descriptor, product, feature, component, null) == 0)
                {
                    productCode = NullIfEmpty(new string(product));
                    componentCode = NullIfEmpty(new string(component));
                }
            }

            productCode ??= GuidOrNull(block.ProductCode);
            componentCode ??= GuidOrNull(block.ComponentId);

            // Without component code only Windows Installer could provide the component
            if (productCode == null || componentCode == null)
            {
                return null;
            }

            uint length = 0;

            var state = PInvoke.MsiGetComponentPath(productCode, componentCode, Span<char>.Empty, ref length);

            if (state is not (INSTALLSTATE.INSTALLSTATE_LOCAL or INSTALLSTATE.INSTALLSTATE_SOURCE or INSTALLSTATE.INSTALLSTATE_MOREDATA) || length == 0)
            {
                return null;
            }

            var buffer = new char[length + 1];
            length = (uint)buffer.Length;

            state = PInvoke.MsiGetComponentPath(productCode, componentCode, buffer, ref length);

            if (state is not (INSTALLSTATE.INSTALLSTATE_LOCAL or INSTALLSTATE.INSTALLSTATE_SOURCE))
            {
                return null;
            }

            var path = new string(buffer, 0, (int)length);

            // Components with a registry key path return "rr:\..."
            return path.Length > 2 && char.IsAsciiDigit(path[0]) && char.IsAsciiDigit(path[1]) && path[2] == ':' ? null : path;
        }

        private static LnkFile Load(string fileName)
        {
            // For ANSI strings, as the file loader of the parser library
            const int codePage = 1252;

            using var file = CyFileForensic.OpenRead(fileName);
            using var buffer = new MemoryStream();

            file.CopyTo(buffer);

            return new LnkFile(buffer.ToArray(), fileName, codePage);
        }

        private static string Concat(string basePath, string? suffix)
        {
            if (string.IsNullOrEmpty(suffix))
            {
                return basePath;
            }

            return basePath.EndsWith('\\') ? basePath + suffix : basePath + "\\" + suffix;
        }

        private static string? NullIfEmpty(string? value)
        {
            value = value?.TrimEnd('\0');

            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static string? GuidOrNull(string? value) => Guid.TryParse(value, out var guid) ? guid.ToString("B").ToUpperInvariant() : null;

        [LibraryImport("msi.dll", EntryPoint = "MsiDecomposeDescriptorW", StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static unsafe partial uint MsiDecomposeDescriptor(string szDescriptor, char* szProductCode, char* szFeatureId, char* szComponentCode, uint* pcchArgsOffset);
    }
}
