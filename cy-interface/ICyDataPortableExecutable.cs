namespace cysirt.kraken.core
{
    /// <summary>
    /// Portable executable data of a module.
    /// </summary>
    public interface ICyDataPortableExecutable
    {
        /// <summary>".Net", "x86", "x64", "ARM", "ARM64" or "Unknown (0x...)" with the machine type.</summary>
        string? BinaryType { get; }

        /// <summary>From modules loaded with the first call only. With the imported functions.</summary>
        ICyDataPortableExecutableFunctionImport[]? DelayImportedFunctions { get; }

        /// <summary>Only if requested.</summary>
        ICyDataPortableExecutableFunctionExport[]? ExportedFunctions { get; }

        /// <summary>Imphash.</summary>
        string? ImportHash { get; }

        /// <summary>Only if requested.</summary>
        ICyDataPortableExecutableFunctionImport[]? ImportedFunctions { get; }

        /// <summary>"Exe", "Dll" or "Driver".</summary>
        string? ModuleType { get; }
    }
}
