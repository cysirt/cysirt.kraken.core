namespace cysirt.kraken.core
{
    internal class CyDataZoneIdentifier : ICyDataZoneIdentifier
    {
        public int? ZoneId { get; set; }
        public string? Zone { get; set; }
        public string? ReferrerUrl { get; set; }
        public string? HostUrl { get; set; }
    }
}
