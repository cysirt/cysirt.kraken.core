namespace cysirt.kraken.core
{
    /// <summary>
    /// An Authenticode signature with its signing certificate.
    /// </summary>
    public interface ICyDataAuthenticodeSignature
    {
        string? Issuer { get; }

        string? Serial { get; }

        string? Subject { get; }

        string? Thumbprint { get; }

        string? ValidFrom { get; }

        string? ValidUntil { get; }

        ICyDataAuthenticodeSignaturePublisher? Publisher { get; }

        IList<ICyDataAuthenticodeSignatureTimestamp>? TimestampSignatures { get; }
    }
}
