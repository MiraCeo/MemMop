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
    public void AShareOfTenPercentOrMoreDropsTheDecimal()
    {
        var row = new ProcessUsage("chrome", 17, 8 * Gigabyte, 32 * Gigabyte);

        Assert.Equal("25%", row.Share);
    }

    /// <summary>
    /// Below ten percent the decimal stays: against a 32 GB machine most of the list is one percent or
    /// less, and rounding those to whole numbers would print a column of 0% and 1%.
    /// </summary>
    [Fact]
    public void AShareBelowTenPercentKeepsOneDecimal()
    {
        var row = new ProcessUsage("chrome", 17, (long)(1.4 * Gigabyte), (long)(31.2 * Gigabyte));

        Assert.Equal("4.5%", row.Share);
    }

    /// <summary>Nothing smaller than a tenth is printed; a column of 0.0% would be a column of lies.</summary>
    [Fact]
    public void AShareNeverReadsBelowATenth()
    {
        Assert.Equal("0.1%", new ProcessUsage("tiny", 1, 1L * 1024 * 1024, 32 * Gigabyte).Share);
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
