namespace cysirt.kraken.core
{
    /// <summary>
    /// Content of the AmCache hive (Amcache.hve), in the new (Windows 10 and later) or old format.
    /// </summary>
    public interface ICyDataAmCache
    {
        ICyDataAmCacheProgramNew[]? ProgramNew { get; }

        /// <summary>Files not associated with an installed program.</summary>
        ICyDataAmCacheFileNew[]? UnassociatedFileNew { get; }

        ICyDataAmCacheProgramOld[]? ProgramOld { get; }

        /// <summary>Files not associated with an installed program.</summary>
        ICyDataAmCacheFileOld[]? UnassociatedFileOld { get; }
    }
}
