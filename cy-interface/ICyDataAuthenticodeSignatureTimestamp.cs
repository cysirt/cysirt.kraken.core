namespace cysirt.kraken.core
{
    /// <summary>
    /// Timestamp of an Authenticode signature with the certificate of the timestamp authority.
    /// </summary>
    public interface ICyDataAuthenticodeSignatureTimestamp
    {
        /// <summary>Signing time confirmed by the timestamp.</summary>
        string? Date { get; }

        string? Issuer { get; }

        string? Serial { get; }

        string? Subject { get; }

        string? Thumbprint { get; }

        string? ValidFrom { get; }

        string? ValidUntil { get; }
    }
}
