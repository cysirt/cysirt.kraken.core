using cysirt.foundation;

namespace cysirt.kraken.core
{
    // Ordinal like NTFS (see CyCacheFile)
    internal sealed class CyCacheModule : CyCache<CyCacheModule, string, ICyDataModule>
    {
        public CyCacheModule() : base(StringComparer.OrdinalIgnoreCase) { }
    }
}
