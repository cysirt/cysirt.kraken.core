namespace cysirt.kraken.core
{
    internal class CyDataProcessAccount : ICyDataProcessAccount
    {
        public string? User { get; set; }
        public string? Domain { get; set; }
        public string? Sid { get; set; }
    }
}
