namespace cysirt.kraken.core
{
    internal class CyDataPortableExecutable : ICyDataPortableExecutable
    {
        public string? BinaryType { get; set; }
        public ICyDataPortableExecutableFunctionImport[]? DelayImportedFunctions { get; set; }
        public ICyDataPortableExecutableFunctionExport[]? ExportedFunctions { get; set; }
        public string? ImportHash { get; set; }
        public ICyDataPortableExecutableFunctionImport[]? ImportedFunctions { get; set; }
        public string? ModuleType { get; set; }
    }
}
