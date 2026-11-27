using MemMop.Core;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// The list behind the statistics page and the "last clean" card. It is newest-first, which is the opposite
/// order from the memory history, and the two are easy to mix up.
/// </summary>
public sealed class CleanHistoryTests
{
    private static CleanRecord Record(int minute, params (string Area, long Freed)[] areas) =>
        new(new DateTime(2026, 1, 1, 12, minute, 0), automatic: false, TimeSpan.FromSeconds(1), areas);

    [Fact]
    public void CapacityMustBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CleanHistory(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CleanHistory(-3));
    }

    [Fact]
    public void NewestRunComesFirst()
    {
        var history = new CleanHistory(10);

        history.Add(Record(1));
        history.Add(Record(2));
        history.Add(Record(3));

        Assert.Equal(new DateTime(2026, 1, 1, 12, 3, 0), history.Records[0].At);
        Assert.Equal(new DateTime(2026, 1, 1, 12, 1, 0), history.Records[2].At);
    }

    [Fact]
    public void OldestRunIsDroppedWhenFull()
    {
        var history = new CleanHistory(2);

        history.Add(Record(1));
        history.Add(Record(2));
        history.Add(Record(3));

        Assert.Equal(2, history.Records.Count);
        Assert.Equal(new DateTime(2026, 1, 1, 12, 3, 0), history.Records[0].At);
        Assert.Equal(new DateTime(2026, 1, 1, 12, 2, 0), history.Records[1].At);
    }

    [Fact]
    public void ThereIsNoLatestBeforeTheFirstRun()
    {
        Assert.Null(new CleanHistory(5).Latest);
    }

    [Fact]
    public void LatestIsTheNewestRun()
    {
        var history = new CleanHistory(5);

        history.Add(Record(1));
        history.Add(Record(9));

        Assert.Equal(new DateTime(2026, 1, 1, 12, 9, 0), history.Latest!.At);
    }

    [Fact]
    public void ClearEmptiesTheList()
    {
        var history = new CleanHistory(5);
        history.Add(Record(1));

        history.Clear();

        Assert.Empty(history.Records);
        Assert.Null(history.Latest);
    }

    /// <summary>
    /// A failing area can report a negative figure. Summing it would let one failure eat another area's
    /// real release, so the total counts only what actually came back.
    /// </summary>
    [Fact]
    public void TotalFreedIgnoresNegativeEntries()
    {
        var record = Record(1, ("StandbyList", 100), ("WorkingSet", -50), ("RegistryCache", 25));

        Assert.Equal(125, record.TotalFreed);
    }

    [Fact]
    public void TotalFreedOfAnEmptyRunIsZero()
    {
        Assert.Equal(0, Record(1).TotalFreed);
    }
}
