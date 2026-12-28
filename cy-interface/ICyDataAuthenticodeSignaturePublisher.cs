namespace cysirt.kraken.core
{
    /// <summary>
    /// Publisher information of an Authenticode signature.
    /// </summary>
    public interface ICyDataAuthenticodeSignaturePublisher
    {
        /// <summary>Description of the signed content.</summary>
        string? Description { get; }

        string? Url { get; }
    }
}
