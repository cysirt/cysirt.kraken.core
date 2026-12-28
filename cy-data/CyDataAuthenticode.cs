namespace cysirt.kraken.core
{
    internal class CyDataAuthenticode : ICyDataAuthenticode
    {
        public string? State { get; set; }
        public string? SignatureType { get; set; }
        public string? CatalogFile { get; set; }
        public ICyDataAuthenticodeSignature[]? Signatures { get; set; }
    }
}
