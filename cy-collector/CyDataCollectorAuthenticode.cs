using Microsoft.Win32.SafeHandles;
using PeNet;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal class CyDataCollectorAuthenticode
    {
        /// <summary>
        /// Collects the embedded signature or, without one, the signature of the security catalog that lists the file.
        /// </summary>
        /// <param name="file">Opened with <see cref="CyFileForensic.OpenRead"/>.</param>
        /// <param name="peFile">Null if the file is no portable executable.</param>
        /// <returns>Null if the collection failed.</returns>
        public static ICyDataAuthenticode? Collect(string fileName, SafeFileHandle file, PeFile? peFile)
        {
            try
            {
                var signedData = CyDataCollectorAuthenticodeSignature.ReadEmbeddedSignature(peFile);
                var state = CyDataCollectorAuthenticodeSignature.Verify(file, fileName);

                // The catalog check hashes the whole file again
                CyCancellation.ThrowIfRequested();

                if (state == "NoSignature" && CyDataCollectorAuthenticodeCatalog.Verify(fileName) is { } catalog)
                {
                    return new CyDataAuthenticode()
                    {
                        State = catalog.State,
                        SignatureType = "Catalog",
                        CatalogFile = catalog.CatalogFile,

                        // The catalog file is signed data itself
                        Signatures = GetSignatures(ReadCatalog(catalog.CatalogFile))
                    };
                }

                return new CyDataAuthenticode()
                {
                    State = state,
                    SignatureType = state == "NoSignature" ? null : "Embedded",
                    Signatures = GetSignatures(signedData)
                };
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of authenticode data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static byte[] ReadCatalog(string catalogFile)
        {
            using var file = CyFileForensic.OpenRead(catalogFile);
            using var buffer = new MemoryStream();

            file.CopyTo(buffer);

            return buffer.ToArray();
        }

        private static ICyDataAuthenticodeSignature[]? GetSignatures(byte[]? signedData)
        {
            if (signedData == null)
            {
                return null;
            }

            var resultCollection = new List<ICyDataAuthenticodeSignature>();

            try
            {
                foreach (var item in CyDataCollectorAuthenticodeSignature.GetSignatures(signedData))
                {
                    var signingCertificate = item.Certificate;

                    var resultData = new CyDataAuthenticodeSignature();

                    if (signingCertificate != null)
                    {
                        resultData.Issuer = signingCertificate.Issuer;
                        resultData.Serial = signingCertificate.SerialNumber;
                        resultData.Subject = signingCertificate.Subject;
                        resultData.Thumbprint = signingCertificate.Thumbprint.ToLowerInvariant();
                        resultData.ValidFrom = signingCertificate.NotBefore.ToUniversalTime().ToStringIso();
                        resultData.ValidUntil = signingCertificate.NotAfter.ToUniversalTime().ToStringIso();
                    }

                    if (item.HasPublisher)
                    {
                        resultData.Publisher = new CyDataAuthenticodeSignaturePublisher()
                        {
                            Description = item.PublisherDescription,
                            Url = item.PublisherUrl
                        };
                    }

                    var resultCollectionTimestamp = new List<ICyDataAuthenticodeSignatureTimestamp>();

                    foreach (var timestamp in item.Timestamps)
                    {
                        var timestampCertificate = timestamp.Certificate;

                        if (timestampCertificate != null)
                        {
                            resultCollectionTimestamp.Add(new CyDataAuthenticodeSignatureTimestamp()
                            {
                                Date = timestamp.Time?.ToStringIso(),
                                Issuer = timestampCertificate.Issuer,
                                Serial = timestampCertificate.SerialNumber,
                                Subject = timestampCertificate.Subject,
                                Thumbprint = timestampCertificate.Thumbprint.ToLowerInvariant(),
                                ValidFrom = timestampCertificate.NotBefore.ToUniversalTime().ToStringIso(),
                                ValidUntil = timestampCertificate.NotAfter.ToUniversalTime().ToStringIso()
                            });
                        }
                    }

                    if (resultCollectionTimestamp.Count > 0)
                    {
                        resultData.TimestampSignatures = resultCollectionTimestamp;
                    }

                    resultCollection.Add(resultData);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of authenticode data details failed (reason: \"{e.ToMessage()}\")");
            }

            return resultCollection.Count > 0 ? [.. resultCollection] : null;
        }
    }
}
