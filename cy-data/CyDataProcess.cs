namespace cysirt.kraken.core
{
    internal class CyDataProcess : ICyDataProcess
    {
        public string? Name { get; set; }
        public string? FileName { get; set; }
        public string? CommandLine { get; set; }
        public int Id { get; set; }
        public int ParentId { get; set; }
        public int SessionId { get; set; }
        public string? StartTime { get; set; }
        public string? MainWindowTitle { get; set; }
        public ICyDataProcessAccount? Account { get; set; }
        public string? IntegrityLevel { get; set; }
        public string? LogonId { get; set; }
        public ICyDataModule? Module { get; set; }
        public string[]? ModulePaths { get; set; }
        public ICyDataModule[]? Modules { get; set; }
    }
}
