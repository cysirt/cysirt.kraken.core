namespace cysirt.kraken.core
{
    /// <summary>
    /// Functions a portable executable imports from one module.
    /// </summary>
    public interface ICyDataPortableExecutableFunctionImport
    {
        /// <summary>E.g. "kernel32.dll".</summary>
        string? Module { get; }

        /// <summary>Imports by ordinal as "#ordinal", e.g. "#17".</summary>
        string[]? Functions { get; }
    }
}
