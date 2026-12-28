using cysirt.foundation;

namespace cysirt.kraken.core
{
    // Ordinal like NTFS: a culture comparison ignores e.g. U+00AD (soft hyphen), a look-alike file would get the cached data
    // of the original
    internal sealed class CyCacheFile : CyCache<CyCacheFile, string, ICyDataFile>
    {
        public CyCacheFile() : base(StringComparer.OrdinalIgnoreCase) { }
    }

}
