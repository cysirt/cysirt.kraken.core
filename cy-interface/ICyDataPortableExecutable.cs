namespace cysirt.kraken.core
{
    /// <summary>
    /// Portable executable data of a module.
    /// </summary>
    public interface ICyDataPortableExecutable
    {
        /// <summary>"x86", "x64" or ".Net".</summary>
        string? BinaryType { get; }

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
