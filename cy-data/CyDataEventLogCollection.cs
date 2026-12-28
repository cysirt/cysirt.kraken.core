namespace cysirt.kraken.core
{
    internal class CyDataEventLogCollection : ICyDataEventLogCollection
    {
        public ICyDataEventLogConfiguration? Configuration { get; set; }
        public ICyDataEventLogChannel[]? Channels { get; set; }
        public ICyDataEventLog[]? Events { get; set; }
    }
}
