namespace cysirt.kraken.core
{
    internal class CyDataPortableExecutableFunctionExport : ICyDataPortableExecutableFunctionExport
    {
        public string? ForwardName { get; set; }
        public string? Name { get; set; }
        public ushort Ordinal { get; set; }
    }
}
