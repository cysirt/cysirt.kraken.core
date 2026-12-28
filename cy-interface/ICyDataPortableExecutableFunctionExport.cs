namespace cysirt.kraken.core
{
    /// <summary>
    /// A function exported by a portable executable.
    /// </summary>
    public interface ICyDataPortableExecutableFunctionExport
    {
        /// <summary>Target of a forwarded export, e.g. "NTDLL.RtlAllocateHeap".</summary>
        string? ForwardName { get; }

        /// <summary>Null for exports by ordinal only.</summary>
        string? Name { get; }

        ushort Ordinal { get; }
    }
}
