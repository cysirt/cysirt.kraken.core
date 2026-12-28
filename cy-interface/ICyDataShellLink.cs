namespace cysirt.kraken.core
{
    /// <summary>
    /// A shell link (.lnk) with its target.
    /// </summary>
    public interface ICyDataShellLink : ICyDataFileSystemObject
    {
        /// <summary>The link file itself.</summary>
        ICyDataFile? File { get; }

        /// <summary>Null without file system target (e.g. shell namespace items only).</summary>
        string? TargetPath { get; }

        ICyDataFileSystemObject? FileObjectTarget { get; }
    }
}
