using System.Diagnostics;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Configuration of the collection.
    /// </summary>
    public interface ICyCoreConfiguration
    {
        /// <summary>
        /// Data sets to collect.
        /// </summary>
        [Flags]
        public enum CollectOption : uint
        {
            None = 0,
            AmCache = 1 << 0,
            ApplicationCompatibilityCache = 1 << 1,
            DnsCache = 1 << 2,
            Driver = 1 << 3,
            EventLog = 1 << 4,
            AutoStart = 1 << 5,
            Prefetch = 1 << 6,
            Process = 1 << 7,
            Service = 1 << 8,
            TcpConnection = 1 << 9,
            UdpConnection = 1 << 10,
            UserAccount = 1 << 11,
            UsnJournal = 1 << 12,
            BrowserHistory = 1 << 13,
            LogonSession = 1 << 14,
            NetworkConfiguration = 1 << 15,
            SecurityConfiguration = 1 << 16,
            UsbDevice = 1 << 17,
            UserActivity = 1 << 18,

            All = AmCache | ApplicationCompatibilityCache | AutoStart | BrowserHistory | DnsCache | Driver | EventLog |
                  LogonSession | NetworkConfiguration | Prefetch | Process | SecurityConfiguration | Service | TcpConnection |
                  UdpConnection | UsbDevice | UserAccount | UserActivity | UsnJournal
        }

        /// <summary>
        /// Arguments of TCP connections and UDP endpoints.
        /// </summary>
        [Flags]
        public enum ConnectionArgument : uint
        {
            None = 0,

            /// <summary>Reverse DNS lookups of the addresses; off by default, the owner of the DNS server of an address may notice them.</summary>
            ResolveHostNames = 1 << 0
        }

        [Flags]
        public enum EventLogArgument : uint
        {
            None = 0,

            /// <summary>Adds the rendered message text (in the language of the collecting system).</summary>
            IncludeMessage = 1 << 0
        }

        /// <summary>
        /// Output formats, several at once; without a format, one JSON file per data set.
        /// </summary>
        [Flags]
        public enum OutputOption : uint
        {
            None = 0,

            /// <summary>Zips the files of the chosen formats.</summary>
            Compressed = 1 << 0,

            /// <summary>All data sets in one JSON file.</summary>
            Json = 1 << 1,

            /// <summary>One JSON file per data set.</summary>
            JsonSplit = 1 << 2,

            /// <summary>All data sets in one SQLite database.</summary>
            Sqlite = 1 << 3
        }

        /// <summary>
        /// Additional data of portable executables.
        /// </summary>
        [Flags]
        public enum DataOption : uint
        {
            None = 0,
            PortableExecutableFunctionExport = 1 << 0,
            PortableExecutableFunctionImport = 1 << 1,
            All = PortableExecutableFunctionExport | PortableExecutableFunctionImport
        }

        CollectOption CollectOptions { get; set; }

        /// <summary>
        /// Data sets collected without file objects: the referenced files are not read, their paths stay.
        /// </summary>
        CollectOption NoFileObjects { get; set; }

        /// <summary>
        /// Days of USN journal changes to collect, null for all; the file listing is always complete.
        /// </summary>
        int? UsnJournalDays { get; set; }

        /// <summary>
        /// Days of prefetch files to collect by their last run, null for all.
        /// </summary>
        int? PrefetchDays { get; set; }

        ConnectionArgument TcpConnectionArguments { get; set; }

        ConnectionArgument UdpConnectionArguments { get; set; }

        EventLogArgument EventLogArguments { get; set; }

        /// <summary>
        /// Days of event log data to collect, null for all.
        /// </summary>
        int? EventLogDays { get; set; }

        /// <summary>
        /// Days of browser history to collect, null for all.
        /// </summary>
        int? BrowserHistoryDays { get; set; }

        DataOption DataOptions { get; set; }

        string? OutputDirectory { get; set; }

        OutputOption OutputOptions { get; set; }

        ProcessPriorityClass ProcessPriority { get; set; }

        /// <summary>
        /// Receives a synchronous report at the start and end of every collector, null for none.
        /// </summary>
        IProgress<CyCoreProgress>? Progress { get; set; }
    }
}
