using cysirt.foundation;

namespace cysirt.kraken.core
{
    // Drive letter of a prefetch volume device name
    internal sealed class CyCachePrefetchVolume : CyCache<CyCachePrefetchVolume, string, string>
    {
        public CyCachePrefetchVolume() : base(StringComparer.OrdinalIgnoreCase) { }
    }
}
