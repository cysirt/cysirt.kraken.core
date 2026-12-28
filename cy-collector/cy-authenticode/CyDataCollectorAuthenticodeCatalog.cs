using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Cryptography.Catalog;
using Windows.Win32.Security.WinTrust;
using Windows.Win32.Storage.FileSystem;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Catalog signatures: most system files are not signed themselves, their hash is listed in a signed security catalog.
    /// Verified like sigcheck, without network access.
    /// </summary>
    internal static class CyDataCollectorAuthenticodeCatalog
    {
        // SHA-256 since Windows 8, older catalogs SHA-1
        private static readonly string[] HashAlgorithms = ["SHA256", "SHA1"];

        /// <returns>Null if no catalog lists the file.</returns>
        public static (string CatalogFile, string State)? Verify(string fileName)
        {
            FileStream stream;

            try
            {
                stream = CyFileForensic.OpenRead(fileName);
            }
            catch (IOException)
            {
                return null;
            }

            using (stream)
            {
                foreach (var algorithm in HashAlgorithms)
                {
                    if (Verify(stream.SafeFileHandle, fileName, algorithm) is { } result)
                    {
                        return result;
                    }
                }
            }

            return null;
        }

        private static unsafe (string CatalogFile, string State)? Verify(SafeFileHandle file, string fileName, string algorithm)
        {
            if (!PInvoke.CryptCATAdminAcquireContext2(out nint catalogAdmin, null, algorithm, null))
            {
                return null;
            }

            nint catalogContext = 0;

            try
            {
                uint hashLength = 0;
                PInvoke.CryptCATAdminCalcHashFromFileHandle2(catalogAdmin, file, ref hashLength, Span<byte>.Empty);

                if (hashLength == 0)
                {
                    return null;
                }

                var hash = new byte[hashLength];

                if (!PInvoke.CryptCATAdminCalcHashFromFileHandle2(catalogAdmin, file, ref hashLength, hash))
                {
                    return null;
                }

                catalogContext = PInvoke.CryptCATAdminEnumCatalogFromHash(catalogAdmin, hash);

                if (catalogContext == 0)
                {
                    return null;
                }

                var catalog = new CATALOG_INFO { cbStruct = (uint)sizeof(CATALOG_INFO) };

                if (!PInvoke.CryptCATCatalogInfoFromContext(catalogContext, ref catalog, 0))
                {
                    return null;
                }

                var catalogFile = catalog.wszCatalogFile.ToString();

                var memberTag = Convert.ToHexString(hash);

                fixed (char* catalogFilePtr = catalogFile)
                fixed (char* memberTagPtr = memberTag)
                fixed (char* fileNamePtr = fileName)
                fixed (byte* hashPtr = hash)
                {
                    var catalogInfo = new WINTRUST_CATALOG_INFO
                    {
                        cbStruct = (uint)sizeof(WINTRUST_CATALOG_INFO),
                        pcwszCatalogFilePath = catalogFilePtr,
                        pcwszMemberTag = memberTagPtr,
                        pcwszMemberFilePath = fileNamePtr,
                        hMemberFile = new HANDLE(file.DangerousGetHandle()),
                        pbCalculatedFileHash = hashPtr,
                        cbCalculatedFileHash = hashLength,
                        hCatAdmin = catalogAdmin
                    };

                    var data = new WINTRUST_DATA
                    {
                        cbStruct = (uint)sizeof(WINTRUST_DATA),
                        dwUIChoice = WINTRUST_DATA_UICHOICE.WTD_UI_NONE,
                        fdwRevocationChecks = WINTRUST_DATA_REVOCATION_CHECKS.WTD_REVOKE_NONE,
                        dwUnionChoice = WINTRUST_DATA_UNION_CHOICE.WTD_CHOICE_CATALOG,
                        dwStateAction = WINTRUST_DATA_STATE_ACTION.WTD_STATEACTION_VERIFY,

                        // The collection must not contact the internet
                        dwProvFlags = WINTRUST_DATA_PROVIDER_FLAGS.WTD_REVOCATION_CHECK_NONE | WINTRUST_DATA_PROVIDER_FLAGS.WTD_CACHE_ONLY_URL_RETRIEVAL
                    };

                    data.Anonymous.pCatalog = &catalogInfo;

                    var action = PInvoke.WINTRUST_ACTION_GENERIC_VERIFY_V2;

                    var result = PInvoke.WinVerifyTrust(default, ref action, &data);

                    data.dwStateAction = WINTRUST_DATA_STATE_ACTION.WTD_STATEACTION_CLOSE;
                    PInvoke.WinVerifyTrust(default, ref action, &data);

                    return (catalogFile, CyDataCollectorAuthenticodeSignature.GetState(result));
                }
            }
            finally
            {
                if (catalogContext != 0)
                {
                    PInvoke.CryptCATAdminReleaseCatalogContext(catalogAdmin, catalogContext, 0);
                }

                PInvoke.CryptCATAdminReleaseContext(catalogAdmin, 0);
            }
        }
    }
}
