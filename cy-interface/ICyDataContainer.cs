using System.Text.Json.Serialization;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Named container of a data set; times in the data are ISO 8601 strings in UTC.
    /// </summary>
    /// <remarks>
    /// Every container type must be registered here, otherwise it is not serialized.
    /// </remarks>
    [JsonDerivedType(typeof(CyDataContainer<ICyDataMeta>))]
    [JsonDerivedType(typeof(CyDataContainer<ICyDataAmCache>))]
    [JsonDerivedType(typeof(CyDataContainer<ICyDataEventLogCollection>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataApplicationCompatibilityCache>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataAutoStartEntry>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataBrowserHistory>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataDnsCache>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataDriver>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataPrefetch>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataProcess>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataService>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataUserAccount>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataTcpConnection>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataUdpConnection>>))]
    [JsonDerivedType(typeof(CyDataContainer<List<ICyDataUsnJournal>>))]
    public interface ICyDataContainer
    {
        /// <summary>Name of the data set, also the output file name.</summary>
        string? Name { get; }
    }
}
