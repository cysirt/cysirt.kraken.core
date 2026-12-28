namespace cysirt.kraken.core
{
    internal class CyDataAuthenticodeSignature : ICyDataAuthenticodeSignature
    {
        public string? Issuer { get; set; }
        public string? Serial { get; set; }
        public string? Subject { get; set; }
        public string? Thumbprint { get; set; }
        public string? ValidFrom { get; set; }
        public string? ValidUntil { get; set; }
        public ICyDataAuthenticodeSignaturePublisher? Publisher { get; set; }
        public IList<ICyDataAuthenticodeSignatureTimestamp>? TimestampSignatures { get; set; }
    }
}
