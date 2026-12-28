using System.Globalization;
using PeNet;
using PeNet.Header.Pe;
using Windows.Win32;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Collects the version resource of a file.
    /// </summary>
    internal class CyDataCollectorFileVersionInformation
    {
        // RT_VERSION
        private const uint VersionResourceType = 16;

        // Tried if the string table of the translation has no file version (like FileVersionInfo)
        private static readonly uint[] FallbackLanguageCodePages = [0x040904B0, 0x040904E4, 0x04090000];

        /// <summary>
        /// The values of FileVersionInfo, but of the file itself and read through <see cref="CyFileForensic.OpenRead"/>.
        /// </summary>
        /// <remarks>
        /// FileVersionInfo opens the file by path and reports the values of the .mui file for system files.
        /// </remarks>
        public static ICyDataFileVersionInformation? Collect(string fileName)
        {
            if (File.Exists(fileName))
            {
                try
                {
                    using var file = CyFileForensic.OpenRead(fileName);

                    var resultData = new CyDataFileVersionInformation
                    {
                        FileName = fileName
                    };

                    if (PeFile.TryParse(file, out var peFile) && peFile != null && ReadVersionResource(peFile) is { } versionResource)
                    {
                        ReadVersionInformation(versionResource, resultData);
                    }

                    return resultData;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    CyLog.Warning($"Collection of file version info data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
                }
            }
            else
            {
                CyLog.Warning($"File \"{fileName}\" does not exist");
            }

            return null;
        }

        /// <summary>
        /// Reads the raw VS_VERSIONINFO: name 1 (or the first), in the language Windows loads.
        /// </summary>
        public static byte[]? ReadVersionResource(PeFile peFile)
        {
            var type = peFile.ImageResourceDirectory?.DirectoryEntries?.FirstOrDefault(entry => entry is { IsIdEntry: true } && entry.ID == VersionResourceType);
            var names = type?.ResourceDirectory?.DirectoryEntries;
            var name = names?.FirstOrDefault(entry => entry is { IsIdEntry: true, ID: 1 }) ?? names?.FirstOrDefault(entry => entry != null);
            var languages = name?.ResourceDirectory?.DirectoryEntries?.Where(entry => entry?.ResourceDataEntry != null).Select(entry => entry!).ToList();
            var data = SelectLanguage(languages)?.ResourceDataEntry;

            if (data == null || data.Size1 == 0 || peFile.ImageSectionHeaders is not { } sectionHeaders ||
                !data.OffsetToData.TryRvaToOffset(sectionHeaders, out var offset) || offset + (long)data.Size1 > peFile.RawFile.Length)
            {
                return null;
            }

            return peFile.RawFile.AsSpan(offset, data.Size1).ToArray();
        }

        // Like the resource loader: neutral, user interface language (exact, then primary), English (United States), the first
        private static ImageResourceDirectoryEntry? SelectLanguage(List<ImageResourceDirectoryEntry>? languages)
        {
            if (languages == null || languages.Count == 0)
            {
                return null;
            }

            var userInterface = (uint)CultureInfo.InstalledUICulture.LCID;

            return languages.FirstOrDefault(entry => entry.ID == 0)
                ?? languages.FirstOrDefault(entry => entry.ID == userInterface)
                ?? languages.FirstOrDefault(entry => (entry.ID & 0x3FF) == (userInterface & 0x3FF))
                ?? languages.FirstOrDefault(entry => entry.ID == 0x0409)
                ?? languages[0];
        }

        // Like FileVersionInfo: the string table of the first translation, a fallback if it has no file version
        private static unsafe void ReadVersionInformation(byte[] versionResource, CyDataFileVersionInformation resultData)
        {
            // Twice the size like GetFileVersionInfo: VerQueryValue may use the space behind the resource
            var block = new byte[versionResource.Length * 2];

            versionResource.CopyTo(block, 0);

            fixed (byte* blockPtr = block)
            {
                var translation = GetTranslation(blockPtr);

                if (!ReadStringTable(blockPtr, translation, resultData))
                {
                    foreach (var languageCodePage in FallbackLanguageCodePages)
                    {
                        if (languageCodePage != translation && ReadStringTable(blockPtr, languageCodePage, resultData))
                        {
                            break;
                        }
                    }
                }

                resultData.Language = GetLanguageName((ushort)(translation >> 16));
            }
        }

        // Language << 16 | code page, English (United States) and Western European if there is none
        private static unsafe uint GetTranslation(byte* block)
        {
            if (PInvoke.VerQueryValue(block, @"\VarFileInfo\Translation", out var value, out var length) && length >= 4)
            {
                return (uint)(((ushort*)value)[0] << 16) | ((ushort*)value)[1];
            }

            return 0x040904E4;
        }

        // True if it has a file version
        private static unsafe bool ReadStringTable(byte* block, uint languageCodePage, CyDataFileVersionInformation resultData)
        {
            var table = $@"\StringFileInfo\{languageCodePage:X8}\";

            resultData.CompanyName = GetString(block, table + "CompanyName");
            resultData.FileDescription = GetString(block, table + "FileDescription");
            resultData.FileVersion = GetString(block, table + "FileVersion");
            resultData.InternalName = GetString(block, table + "InternalName");
            resultData.LegalCopyright = GetString(block, table + "LegalCopyright");
            resultData.OriginalFilename = GetString(block, table + "OriginalFilename");
            resultData.ProductName = GetString(block, table + "ProductName");
            resultData.ProductVersion = GetString(block, table + "ProductVersion");
            resultData.Comments = GetString(block, table + "Comments");
            resultData.LegalTrademarks = GetString(block, table + "LegalTrademarks");
            resultData.PrivateBuild = GetString(block, table + "PrivateBuild");
            resultData.SpecialBuild = GetString(block, table + "SpecialBuild");

            return !string.IsNullOrEmpty(resultData.FileVersion);
        }

        // Empty if it does not exist, like FileVersionInfo
        private static unsafe string GetString(byte* block, string subBlock)
        {
            if (!PInvoke.VerQueryValue(block, subBlock, out var value, out var length) || value == null)
            {
                return string.Empty;
            }

            var text = new ReadOnlySpan<char>(value, (int)length);
            var end = text.IndexOf('\0');

            return new string(end >= 0 ? text[..end] : text);
        }

        // In the language of the system, e.g. "English (United States)"
        private static string GetLanguageName(ushort language)
        {
            Span<char> name = stackalloc char[256];

            var length = PInvoke.VerLanguageName(language, name);

            return length > 0 ? new string(name[..(int)Math.Min(length, (uint)name.Length)]) : string.Empty;
        }
    }
}
