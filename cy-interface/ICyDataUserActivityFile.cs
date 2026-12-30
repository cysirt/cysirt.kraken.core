namespace cysirt.kraken.core
{
    /// <summary>
    /// A file or folder the user opened.
    /// </summary>
    public interface ICyDataUserActivityFile
    {
        /// <summary>"Recent" (folder of links) or "RecentDocs" (registry).</summary>
        string? Source { get; }

        string? Name { get; }

        string? TargetPath { get; }

        string? FirstOpenTime { get; }

        string? LastOpenTime { get; }

        ICyDataFileSystemObject? FileObject { get; }
    }
}
