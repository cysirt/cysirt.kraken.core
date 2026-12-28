using System.Text.Json.Serialization;

namespace cysirt.kraken.core
{
    /// <summary>
    /// A collected file: a module (portable executable), a shell link or a plain file, serialized without type discriminator.
    /// </summary>
    [JsonDerivedType(typeof(CyDataModule))]
    [JsonDerivedType(typeof(CyDataShellLink))]
    [JsonDerivedType(typeof(CyDataFile))]
    public interface ICyDataFileSystemObject
    {
    }
}
