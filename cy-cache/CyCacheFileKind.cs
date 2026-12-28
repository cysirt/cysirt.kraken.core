using cysirt.foundation;

namespace cysirt.kraken.core
{
    internal enum CyFileKind
    {
        File,
        Module,
        ShellLink
    }

    internal sealed record CyCacheFileKindEntry(CyFileKind Kind);

    // By content, determined once per path; ordinal like NTFS (see CyCacheFile)
    internal sealed class CyCacheFileKind : CyCache<CyCacheFileKind, string, CyCacheFileKindEntry>
    {
        public CyCacheFileKind() : base(StringComparer.OrdinalIgnoreCase) { }
    }
}
