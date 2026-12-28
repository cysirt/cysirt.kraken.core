namespace cysirt.kraken.core
{
    internal class CyDataAmCache : ICyDataAmCache
    {
        public ICyDataAmCacheProgramNew[]? ProgramNew { get; set; }
        public ICyDataAmCacheFileNew[]? UnassociatedFileNew { get; set; }
        public ICyDataAmCacheProgramOld[]? ProgramOld { get; set; }
        public ICyDataAmCacheFileOld[]? UnassociatedFileOld { get; set; }
    }
}
