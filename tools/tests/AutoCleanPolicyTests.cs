using MemMop.Core;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// The policy is where "manual" and "automatic" diverge, and it is the only place that decides which
/// areas an unattended run may touch. Getting it wrong is silent: the numbers still move, they just move
/// on things the user did not authorise while he is away.
/// </summary>
public sealed class AutoCleanPolicyTests
{
    /// <summary>The seven areas, in the order the settings page lists them.</summary>
    private static readonly string[] Seven =
    {
        "StandbyList",
        "StandbyListLowPriority",
        "ModifiedPageList",
        "CombinedPageList",
        "SystemFileCache",
        "RegistryCache",
        "WorkingSet",
    };

    [Fact]
    public void ManualRunKeepsEveryAreaInTheOrderGiven()
    {
        var selected = AutoCleanPolicy.SelectForRun(Seven, automatic: false, safeOnly: true);

        Assert.Equal(Seven, selected);
    }

    [Fact]
    public void AutomaticRunWithSafeOnlyKeepsTheConservativeFour()
    {
        var selected = AutoCleanPolicy.SelectForRun(Seven, automatic: true, safeOnly: true);

        Assert.Equal(
            new[] { "StandbyList", "ModifiedPageList", "CombinedPageList", "RegistryCache" },
            selected);
    }

    [Fact]
    public void AutomaticRunWithSafeOnlyOffKeepsEverything()
    {
        var selected = AutoCleanPolicy.SelectForRun(Seven, automatic: true, safeOnly: false);

        Assert.Equal(Seven, selected);
    }

    /// <summary>
    /// Pins the set itself rather than only its effect: SPEC §4.3 names four areas, and a fifth appearing
    /// here would let an unattended run trim working sets.
    /// </summary>
    [Fact]
    public void SafeAreasIsTheFourSpec43Names()
    {
        var sorted = AutoCleanPolicy.SafeAreas
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[] { "CombinedPageList", "ModifiedPageList", "RegistryCache", "StandbyList" },
            sorted);
    }

    [Fact]
    public void IntervalIsNeverDueWhenDisabled()
    {
        var policy = new AutoCleanPolicy();
        var origin = new DateTime(2026, 1, 1, 12, 0, 0);
        policy.MarkIntervalRun(origin);

        Assert.False(policy.IsIntervalDue(origin.AddDays(7), 0));
        Assert.False(policy.IsIntervalDue(origin.AddDays(7), -5));
    }

    [Fact]
    public void IntervalIsNotDueBeforeItElapses()
    {
        var policy = new AutoCleanPolicy();
        var origin = new DateTime(2026, 1, 1, 12, 0, 0);
        policy.MarkIntervalRun(origin);

        Assert.False(policy.IsIntervalDue(origin.AddMinutes(29), 30));
    }

    [Fact]
    public void IntervalIsDueAtExactlyTheInterval()
    {
        var policy = new AutoCleanPolicy();
        var origin = new DateTime(2026, 1, 1, 12, 0, 0);
        policy.MarkIntervalRun(origin);

        Assert.True(policy.IsIntervalDue(origin.AddMinutes(30), 30));
    }

    [Fact]
    public void MarkingARunRestartsTheClock()
    {
        var policy = new AutoCleanPolicy();
        var origin = new DateTime(2026, 1, 1, 12, 0, 0);
        policy.MarkIntervalRun(origin);

        var afterTheRun = origin.AddMinutes(30);
        policy.MarkIntervalRun(afterTheRun);

        // the second run happened, so the next one is a full period later, not immediately
        Assert.False(policy.IsIntervalDue(afterTheRun.AddMinutes(1), 30));
        Assert.True(policy.IsIntervalDue(afterTheRun.AddMinutes(30), 30));
    }

    [Fact]
    public void ThresholdIsNeverDueWhenDisabled()
    {
        var snapshot = MemorySnapshot.FromFigures(total: 100, available: 10);

        Assert.False(AutoCleanPolicy.IsMemoryDue(snapshot, 0));
        Assert.False(AutoCleanPolicy.IsMemoryDue(snapshot, -1));
    }

    [Fact]
    public void ThresholdIsOffWhenTheTotalIsUnknown()
    {
        var snapshot = MemorySnapshot.FromFigures(total: 0, available: 0);

        Assert.False(AutoCleanPolicy.IsMemoryDue(snapshot, 50));
    }

    /// <summary>
    /// "In use" is total minus available. Standby is still available - the user has not lost it - so a
    /// machine that is mostly cache must not read as full. The threshold is written in the same direction
    /// as the home page headline, which is why it is "in use exceeds" and not "available below".
    /// </summary>
    [Fact]
    public void ThresholdCountsUsedNotStandbyCache()
    {
        var snapshot = MemorySnapshot.FromFigures(total: 100, available: 60, standby: 55);

        Assert.True(AutoCleanPolicy.IsMemoryDue(snapshot, 39));
        Assert.False(AutoCleanPolicy.IsMemoryDue(snapshot, 41));
    }

    [Fact]
    public void ThresholdIsStrictlyGreater()
    {
        var snapshot = MemorySnapshot.FromFigures(total: 100, available: 60);

        Assert.False(AutoCleanPolicy.IsMemoryDue(snapshot, 40));
        Assert.True(AutoCleanPolicy.IsMemoryDue(snapshot, 39));
    }
}
