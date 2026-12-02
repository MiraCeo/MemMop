using MemMop.Core;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// What one row of the process table says. The share is a share of the whole machine, which is the only
/// denominator that means the same thing twice; a name carried by one process does not announce a count.
/// </summary>
public sealed class ProcessRowTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    [Fact]
    public void TheShareIsMeasuredAgainstAllOfPhysicalMemory()
    {
        var row = new ProcessUsage("chrome", 17, 8 * Gigabyte, 32 * Gigabyte);

        Assert.Equal("25.0%", row.Share);
    }

    /// <summary>
    /// One decimal, not zero: against a 32 GB machine the largest process in the list is a few percent, and
    /// rounding to whole numbers would print a column of 0% and 1%.
    /// </summary>
    [Fact]
    public void AShareKeepsOneDecimalSoSmallProcessesStillRead()
    {
        var row = new ProcessUsage("chrome", 17, (long)(1.4 * Gigabyte), (long)(31.2 * Gigabyte));

        Assert.Equal("4.5%", row.Share);
    }

    [Fact]
    public void WithoutATotalThereIsNoShare()
    {
        Assert.Equal(string.Empty, new ProcessUsage("chrome", 17, 8 * Gigabyte).Share);
    }

    [Fact]
    public void OneProcessDoesNotAnnounceItsCount()
    {
        Assert.False(new ProcessUsage("steamwebhelper", 1, Gigabyte).ShowInstances);
        Assert.True(new ProcessUsage("chrome", 2, Gigabyte).ShowInstances);
    }
}
