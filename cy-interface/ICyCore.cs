namespace cysirt.kraken.core
{
    /// <summary>
    /// Runs the collection.
    /// </summary>
    public interface ICyCore
    {
        CyCoreResult Invoke();

        Task<CyCoreResult> InvokeAsync(CancellationToken cancellationToken = default);
    }
}
