namespace cysirt.kraken.core
{
    /// <summary>
    /// A loaded kernel driver.
    /// </summary>
    public interface ICyDataDriver
    {
        /// <summary>As reported by the kernel, e.g. "\SystemRoot\System32\drivers\...".</summary>
        string? FileNameNative { get; }

        /// <summary>Win32 path.</summary>
        string? FileName { get; }

        ICyDataFileSystemObject? FileObject { get; }
    }
}
