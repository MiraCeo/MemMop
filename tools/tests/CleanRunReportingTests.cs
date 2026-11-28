using MemMop.Core;
using MemMop.Core.Reclaimers;
using MemMop.ViewModel;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// Two things that were once broken in silence, and the guards that keep them from going quiet again: the
/// whitelist page had no effect on the trimmer, and the balloon announced the run before deciding what to
/// say - so it always said "cleaning…".
/// </summary>
public sealed class CleanRunReportingTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    /// <summary>
    /// The trimmer has to ask the whitelist that is on screen right now. Handing it a copy taken at startup
    /// is the same bug in a slower form: the user edits the page, and nothing changes until a restart.
    /// </summary>
    [Fact]
    public void TheTrimmerAsksForTheWhitelistThatIsOnThePage()
    {
        var vm = new MainViewModel();
        var trimmer = vm.AllReclaimers.OfType<WorkingSetReclaimer>().Single();
        var before = Settings.ExcludedProcesses.ToList();

        try
        {
            Settings.ExcludedProcesses.Clear();
            Assert.Empty(trimmer.ExcludedNow);

            Settings.ExcludedProcesses.Add("chrome");

            Assert.True(
                trimmer.ExcludedNow.Contains("chrome"),
                "the trimmer is holding a list of its own instead of reading the settings");
        }
        finally
        {
            Settings.ExcludedProcesses.Clear();
            Settings.ExcludedProcesses.AddRange(before);
        }
    }

    [Fact]
    public void TheExclusionListIgnoresCase()
    {
        Assert.True(WorkingSetReclaimer.IsExcluded("chrome", new[] { "Chrome" }));
        Assert.True(WorkingSetReclaimer.IsExcluded("Chrome", new[] { "chrome" }));
        Assert.True(WorkingSetReclaimer.IsExcluded("CHROME", new[] { "chrome" }));
    }

    /// <summary>
    /// Whole names only. Stripping ".exe" or accepting a prefix would start matching processes the user never
    /// named, which is the one direction a safety list must never round.
    /// </summary>
    [Fact]
    public void TheExclusionListMatchesWholeNames()
    {
        Assert.False(WorkingSetReclaimer.IsExcluded("chrome.exe", new[] { "chrome" }));
        Assert.False(WorkingSetReclaimer.IsExcluded("chrom", new[] { "chrome" }));
        Assert.False(WorkingSetReclaimer.IsExcluded("chrome helper", new[] { "chrome" }));
    }

    [Fact]
    public void TheExclusionListSkipsNothingWhenItIsEmpty()
    {
        Assert.False(WorkingSetReclaimer.IsExcluded("chrome", Array.Empty<string>()));
    }

    [Fact]
    public void ASuccessfulRunReportsWhatItReleased()
    {
        var summary = MainViewModel.BuildSummary(1, new[] { ("StandbyList", new ReclaimResult(true, 2 * Gigabyte, null)) });

        Assert.Equal(Strings.Current.FreedThisRun(2 * Gigabyte), summary);
    }

    [Fact]
    public void ARunWithFailuresReportsBothCounts()
    {
        var summary = MainViewModel.BuildSummary(
            3,
            new[]
            {
                ("StandbyList", new ReclaimResult(true, 1, null)),
                ("WorkingSet", ReclaimResult.Failure("access denied")),
                ("RegistryCache", ReclaimResult.Failure("access denied")),
            });

        Assert.Equal(Strings.Current.PartialRun(1, 2), summary);
    }

    [Fact]
    public void ARunThatReleasedNothingSaysSo()
    {
        var summary = MainViewModel.BuildSummary(1, new[] { ("StandbyList", new ReclaimResult(true, 0, null)) });

        Assert.Equal(Strings.Current.NothingMeasured, summary);
    }

    /// <summary>
    /// A failing area can come back with a negative figure; letting it through the sum would eat another
    /// area's real release, and the user would read a smaller number than the machine gave back.
    /// </summary>
    [Fact]
    public void AFailedAreaCannotEatAnotherAreasRelease()
    {
        var summary = MainViewModel.BuildSummary(
            2,
            new[]
            {
                ("StandbyList", new ReclaimResult(true, 5 * Gigabyte, null)),
                ("WorkingSet", new ReclaimResult(true, -10 * Gigabyte, null)),
            });

        Assert.Equal(Strings.Current.FreedThisRun(5 * Gigabyte), summary);
    }

    /// <summary>
    /// The line the balloon shows has to be the finished one. Before this was made a single step, the event
    /// fired while the field still held "cleaning…", so the notification always described the run as still in
    /// progress.
    /// </summary>
    [Fact]
    public void TheAnnouncementCarriesTheFinishedSummaryNotThePreviousOne()
    {
        var vm = new MainViewModel();

        string? announced = null;
        vm.CleanCompleted += text => announced = text;

        vm.Complete(1, new[] { ("StandbyList", new ReclaimResult(true, 3 * Gigabyte, null)) });

        Assert.Equal(Strings.Current.FreedThisRun(3 * Gigabyte), announced);
        Assert.Equal(vm.Summary, announced);
    }
}
