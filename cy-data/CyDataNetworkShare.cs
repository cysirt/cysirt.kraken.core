namespace cysirt.kraken.core
{
    internal class CyDataNetworkShare : ICyDataNetworkShare
    {
        public string? Name { get; set; }
        public string? Path { get; set; }
        public string? Description { get; set; }
        public string? Type { get; set; }
        public bool Administrative { get; set; }
    }
}
