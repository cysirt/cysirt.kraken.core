namespace cysirt.kraken.core
{
    internal class CyDataMeta : ICyDataMeta
    {
        public Guid Guid { get; set; }
        public string? DateTime { get; set; }
        public string? TimeZone { get; set; }
        public string? UtcOffset { get; set; }
        public string? User { get; set; }
        public bool Administrator { get; set; }
        public string? Domain { get; set; }
        public string? Machine { get; set; }
        public string? OperatingSystem { get; set; }
        public string? OperatingSystemVersion { get; set; }
        public string? OperatingSystemBuild { get; set; }
        public string? ToolVersion { get; set; }
        public string[]? Privileges { get; set; }
        public string? LastAccessTimeUpdates { get; set; }
        public string? LastAccessTimeUpdateSetting { get; set; }
    }
}
