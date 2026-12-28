namespace cysirt.kraken.core
{
    internal class CyDataHash : ICyDataHash
    {
        public string? Md5 { get; set; }
        public string? Sha1 { get; set; }
        public string? Sha256 { get; set; }
        public string? Sha512 { get; set; }
        public double EntropyShannon { get; set; }
    }
}
