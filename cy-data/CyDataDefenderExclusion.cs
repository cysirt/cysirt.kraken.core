namespace cysirt.kraken.core
{
    internal class CyDataDefenderExclusion : ICyDataDefenderExclusion
    {
        public string? Type { get; set; }
        public string? Value { get; set; }
        public string? Source { get; set; }
        public string? LastModified { get; set; }
    }
}
