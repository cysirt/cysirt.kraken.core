namespace cysirt.kraken.core
{
    /// <summary>
    /// Autoruns category "Known DLLs": DLLs that Windows maps from the system directory for every process, on 64 bit
    /// Windows also from SysWOW64.
    /// </summary>
    internal sealed class CyDataCollectorAutoStartKnownDlls : CyDataCollectorAutoStartCategory
    {
        private const string KnownDllsKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\KnownDLLs";

        public override string Name => "Known DLLs";

        public override void Collect(CyDataCollectorAutoStartContext context)
        {
            using var key = context.Machine.Open(KnownDllsKey);

            if (key == null)
            {
                return;
            }

            var directories = new List<string> { Environment.SystemDirectory };

            if (context.Is64BitOperatingSystem && Environment.GetFolderPath(Environment.SpecialFolder.SystemX86) is { Length: > 0 } systemX86)
            {
                directories.Add(systemX86);
            }

            foreach (var valueName in key.GetValueNames())
            {
                // DllDirectory and DllDirectory32 are the directories, not DLLs
                if (valueName.StartsWith("DllDirectory", StringComparison.OrdinalIgnoreCase) || key.GetValue(valueName) is not string dll || dll.Trim().Length == 0)
                {
                    continue;
                }

                // For both directories like Autoruns, also if a DLL exists in one only
                foreach (var directory in directories)
                {
                    context.Add(Name, key.Path, valueName, dll, Path.Combine(directory, dll.Trim()), true, key.LastWriteTime);
                }
            }
        }
    }
}
