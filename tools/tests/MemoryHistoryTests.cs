using MemMop.Core;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// The ring behind the statistics chart. The chart reads it oldest-first, so an off-by-one in the wraparound
/// does not throw - it silently shifts the whole line by one reading, which looks like a real memory change.
/// </summary>
public sealed class MemoryHistoryTests
{
    private static MemorySample At(int second, long used) =>
        new(new DateTime(2026, 1, 1, 12, 0, 0).AddSeconds(second), used, 0, 0);

    [Fact]
    public void CapacityMustBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MemoryHistory(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MemoryHistory(-1));
    }

    [Fact]
    public void CountStopsAtCapacity()
    {
        var history = new MemoryHistory(3);

        history.Add(At(0, 10));
        history.Add(At(1, 20));

        Assert.Equal(2, history.Count);
        Assert.Equal(3, history.Capacity);

        history.Add(At(2, 30));
        history.Add(At(3, 40));

        Assert.Equal(3, history.Count);
    }

    [Fact]
    public void IndexZeroIsAlwaysTheOldestReadingStillHeld()
    {
        var history = new MemoryHistory(3);

        history.Add(At(0, 10));
        history.Add(At(1, 20));
        history.Add(At(2, 30));
        history.Add(At(3, 40));   // the reading for second 0 falls out here

        Assert.Equal(20, history[0].Used);
        Assert.Equal(30, history[1].Used);
        Assert.Equal(40, history[2].Used);
    }

    [Fact]
    public void IndexOutsideTheHeldReadingsThrows()
    {
        var history = new MemoryHistory(3);
        history.Add(At(0, 10));

        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = history[-1]; });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = history[1]; });
    }

    [Fact]
    public void TailReturnsTheNewestReadingsOldestFirst()
    {
        var history = new MemoryHistory(5);

        for (var i = 0; i < 5; i++)
            history.Add(At(i, i * 10));

        var tail = history.Tail(2);

        Assert.Equal(new long[] { 30, 40 }, tail.Select(sample => sample.Used));
    }

    [Fact]
    public void TailAskingForMoreThanHeldReturnsEverything()
    {
        var history = new MemoryHistory(10);
        history.Add(At(0, 10));
        history.Add(At(1, 20));

        Assert.Equal(2, history.Tail(50).Count);
    }

    [Fact]
    public void TailOfAnEmptyHistoryIsEmpty()
    {
        Assert.Empty(new MemoryHistory(4).Tail(4));
    }

    [Fact]
    public void ClearEmptiesTheRing()
    {
        var history = new MemoryHistory(3);
        history.Add(At(0, 10));
        history.Add(At(1, 20));

        history.Clear();

        Assert.Equal(0, history.Count);

        // and it has to be usable again, not just report zero
        history.Add(At(2, 30));

        Assert.Equal(1, history.Count);
        Assert.Equal(30, history[0].Used);
    }
}
