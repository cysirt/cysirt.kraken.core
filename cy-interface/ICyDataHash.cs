namespace cysirt.kraken.core
{
    /// <summary>
    /// Hashes (hexadecimal) and entropy of the content of a file.
    /// </summary>
    public interface ICyDataHash
    {
        string? Md5 { get; }

        string? Sha1 { get; }

        string? Sha256 { get; }

        string? Sha512 { get; }

        /// <summary>Bits per byte (0 to 8), high values indicate packed or encrypted content.</summary>
        double EntropyShannon { get; }
    }
}
