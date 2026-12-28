namespace cysirt.kraken.core
{
    /// <summary>
    /// Authenticode signature data of a file.
    /// </summary>
    public interface ICyDataAuthenticode
    {
        /// <summary>
        /// "Valid", "NoSignature", "BadDigest", "UnknownProvider", "UnknownSubject", "CertificateExpired", "UntrustedRoot",
        /// "UnknownFailure", "RevokedCertificate", "ExplicitDistrust" or "Invalid (0x...)"; verified offline (cached
        /// revocation lists only).
        /// </summary>
        string? State { get; }

        /// <summary>
        /// "Embedded" or "Catalog" (the hash is listed in a signed security catalog, typical for system files), null if not signed.
        /// </summary>
        string? SignatureType { get; }

        /// <summary>Catalog signatures only.</summary>
        string? CatalogFile { get; }

        /// <summary>Including nested signatures, for catalog signatures those of the catalog.</summary>
        ICyDataAuthenticodeSignature[]? Signatures { get; }
    }
}
