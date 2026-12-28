namespace cysirt.kraken.core
{
    internal class CyDataFileVersionInformation : ICyDataFileVersionInformation
    {
        public string? FileName { get; set; }
        public string? OriginalFilename { get; set; }
        public string? FileDescription { get; set; }
        public string? FileVersion { get; set; }
        public string? InternalName { get; set; }
        public string? ProductName { get; set; }
        public string? ProductVersion { get; set; }
        public string? CompanyName { get; set; }
        public string? LegalCopyright { get; set; }
        public string? LegalTrademarks { get; set; }
        public string? Comments { get; set; }
        public string? Language { get; set; }
        public string? PrivateBuild { get; set; }
        public string? SpecialBuild { get; set; }
    }
}
