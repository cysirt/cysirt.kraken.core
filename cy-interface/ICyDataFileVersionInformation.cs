namespace cysirt.kraken.core
{
    /// <summary>
    /// Version resource of the file itself, for system files not the localized values of the .mui file that
    /// FileVersionInfo and Explorer show.
    /// </summary>
    public interface ICyDataFileVersionInformation
    {
        string? FileName { get; }

        /// <summary>Differs from the file name if the file was renamed.</summary>
        string? OriginalFilename { get; }

        string? FileDescription { get; }

        string? FileVersion { get; }

        string? InternalName { get; }

        string? ProductName { get; }

        string? ProductVersion { get; }

        string? CompanyName { get; }

        string? LegalCopyright { get; }

        string? LegalTrademarks { get; }

        string? Comments { get; }

        string? Language { get; }

        string? PrivateBuild { get; }

        string? SpecialBuild { get; }
    }
}
