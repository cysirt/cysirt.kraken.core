using System.Diagnostics;
using static cysirt.kraken.core.ICyCoreConfiguration;

namespace cysirt.kraken.core
{
    public sealed class CyCoreConfiguration : ICyCoreConfiguration
    {
        private CyCoreConfiguration()
        {
            CollectOptions = CollectOption.None;
            NoFileObjects = CollectOption.None;
            UsnJournalDays = null;
            PrefetchDays = null;
            TcpConnectionArguments = ConnectionArgument.None;
            UdpConnectionArguments = ConnectionArgument.None;
            EventLogArguments = EventLogArgument.None;
            EventLogDays = null;
            BrowserHistoryDays = null;
            DataOptions = DataOption.None;
            OutputDirectory = null;
            OutputOptions = OutputOption.None;
            ProcessPriority = ProcessPriorityClass.Normal;
        }

        public static ICyCoreConfiguration Create()
        {
            return new CyCoreConfiguration();
        }

        public CollectOption CollectOptions { get; set; }

        public CollectOption NoFileObjects { get; set; }

        public int? UsnJournalDays { get; set; }

        public int? PrefetchDays { get; set; }

        public ConnectionArgument TcpConnectionArguments { get; set; }

        public ConnectionArgument UdpConnectionArguments { get; set; }

        public EventLogArgument EventLogArguments { get; set; }

        public int? EventLogDays { get; set; }

        public int? BrowserHistoryDays { get; set; }

        public DataOption DataOptions { get; set; }

        public string? OutputDirectory { get; set; }

        public OutputOption OutputOptions { get; set; }

        public ProcessPriorityClass ProcessPriority { get; set; }

        public IProgress<CyCoreProgress>? Progress { get; set; }
    }
}
