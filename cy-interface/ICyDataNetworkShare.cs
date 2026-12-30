namespace cysirt.kraken.core
{
    /// <summary>
    /// A shared folder, printer or pipe.
    /// </summary>
    public interface ICyDataNetworkShare
    {
        string? Name { get; }

        string? Path { get; }

        string? Description { get; }

        /// <summary>E.g. "Disk", "Printer".</summary>
        string? Type { get; }

        /// <summary>Created by Windows, e.g. "C$".</summary>
        bool Administrative { get; }
    }
}
