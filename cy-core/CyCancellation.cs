namespace cysirt.kraken.core
{
    /// <summary>
    /// The cancellation of the running collection, for the collectors and the helpers deep below them (file data, hashes).
    /// </summary>
    /// <remarks>
    /// Set by the core for its run, it flows into the tasks the run starts. Catch-all blocks must let
    /// <see cref="OperationCanceledException"/> pass, otherwise a cancel counts as error of an entry.
    /// </remarks>
    internal static class CyCancellation
    {
        private static readonly AsyncLocal<CancellationToken> Current = new();

        public static CancellationToken Token => Current.Value;

        /// <exception cref="OperationCanceledException">The collection is cancelled.</exception>
        public static void ThrowIfRequested() => Current.Value.ThrowIfCancellationRequested();

        /// <summary>
        /// Sets the cancellation of the calling flow and the tasks it starts.
        /// </summary>
        public static void Set(CancellationToken token) => Current.Value = token;
    }
}
