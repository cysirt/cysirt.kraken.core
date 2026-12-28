namespace cysirt.kraken.core
{
    /// <summary>
    /// A program entry of the AmCache hive (old format, Root\Programs); the suffix is the registry value name.
    /// </summary>
    public interface ICyDataAmCacheProgramOld
    {
        string? ProgramName_0 { get; }

        string? ProgramVersion_1 { get; }

        string? VendorName_2 { get; }

        string? LanguageCode_3 { get; }

        string? InstallSource_6 { get; }

        string? UninstallRegistryKey_7 { get; }

        string? UnknownGuid_10 { get; }

        string? UnknownGuid_12 { get; }

        string? UninstallGuid_11 { get; }

        int UnknownDword_5 { get; }

        int UnknownDword_13 { get; }

        int UnknownDword_14 { get; }

        int UnknownDword_15 { get; }

        byte[]? UnknownBytes_16 { get; }

        long UnknownQWord_17 { get; }

        int UnknownDword_18 { get; }

        string? InstallDateEpoch_a { get; }

        string? InstallDateEpoch_b { get; }

        string? PathsList_d { get; }

        string? UninstallGuid_f { get; }

        ICyDataAmCacheProgramFile[]? FileLinks { get; }

        string? ProgramId { get; }

        /// <summary>Last write time of the registry key of the entry.</summary>
        string? LastWriteTime { get; }

        ICyDataAmCacheFileOld[]? Files { get; }
    }
}
