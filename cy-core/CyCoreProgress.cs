namespace cysirt.kraken.core
{
    /// <summary>
    /// Progress of a run, reported when a collector starts and ends.
    /// </summary>
    /// <param name="Completed">Finished collectors, successful or not.</param>
    /// <param name="Running">E.g. "process", null between collectors and at the end.</param>
    public sealed record CyCoreProgress(int Completed, int Total, string? Running);
}
