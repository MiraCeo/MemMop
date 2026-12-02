namespace MemMop.Core;

/// <summary>
/// One row of the process table: a name, how many processes carry it, and their combined private working set.
/// </summary>
public sealed class ProcessUsage
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProcessUsage"/> class.
    /// </summary>
    /// <param name="name">The process name as Windows reports it.</param>
    /// <param name="instances">How many processes share the name.</param>
    /// <param name="privateWorkingSet">Combined private working set, in bytes.</param>
    /// <param name="totalBytes">Total physical memory, so the row can say what share it holds; 0 leaves the share blank.</param>
    public ProcessUsage(string name, int instances, long privateWorkingSet, long totalBytes = 0)
    {
        Name = name;
        Instances = instances;
        PrivateWorkingSet = privateWorkingSet;
        TotalBytes = totalBytes;
    }

    /// <summary>Gets the process name.</summary>
    public string Name { get; }

    /// <summary>Gets how many processes carry the name.</summary>
    public int Instances { get; }

    /// <summary>Gets the combined private working set, in bytes.</summary>
    public long PrivateWorkingSet { get; }

    /// <summary>Gets the total physical memory the share is measured against.</summary>
    public long TotalBytes { get; }

    /// <summary>
    /// Gets a value indicating whether the row should say how many processes share the name. One process is
    /// the ordinary case and the number would only be noise; two or more is the thing worth knowing.
    /// </summary>
    public bool ShowInstances => Instances > 1;

    /// <summary>
    /// Gets the share of physical memory this name holds, as "1.2%"; blank when the total is unknown. One
    /// decimal, because against a 32 GB machine every process in the list rounds to 0 or 1 percent and the
    /// column would say nothing.
    /// </summary>
    public string Share => TotalBytes > 0
        ? (PrivateWorkingSet * 100.0 / TotalBytes).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%"
        : string.Empty;

    /// <summary>Gets the formatted size, in MB below one gigabyte.</summary>
    public string Size => PrivateWorkingSet >= 1024L * 1024 * 1024
        ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.#} GB", PrivateWorkingSet / (1024d * 1024 * 1024))
        : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0} MB", PrivateWorkingSet / (1024d * 1024));
}
