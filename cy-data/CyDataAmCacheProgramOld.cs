namespace cysirt.kraken.core
{
    internal class CyDataAmCacheProgramOld : ICyDataAmCacheProgramOld
    {
        public string? ProgramName_0 { get; set; }
        public string? ProgramVersion_1 { get; set; }
        public string? VendorName_2 { get; set; }
        public string? LanguageCode_3 { get; set; }
        public string? InstallSource_6 { get; set; }
        public string? UninstallRegistryKey_7 { get; set; }
        public string? UnknownGuid_10 { get; set; }
        public string? UnknownGuid_12 { get; set; }
        public string? UninstallGuid_11 { get; set; }
        public int UnknownDword_5 { get; set; }
        public int UnknownDword_13 { get; set; }
        public int UnknownDword_14 { get; set; }
        public int UnknownDword_15 { get; set; }
        public byte[]? UnknownBytes_16 { get; set; }
        public long UnknownQWord_17 { get; set; }
        public int UnknownDword_18 { get; set; }
        public string? InstallDateEpoch_a { get; set; }
        public string? InstallDateEpoch_b { get; set; }
        public string? PathsList_d { get; set; }
        public string? UninstallGuid_f { get; set; }
        public ICyDataAmCacheProgramFile[]? FileLinks { get; set; }
        public string? ProgramId { get; set; }
        public string? LastWriteTime { get; set; }
        public ICyDataAmCacheFileOld[]? Files { get; set; }
    }
}
