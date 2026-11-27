using MemMop.Core;
using MemMop.ViewModel;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// The CSV export and the stepped sliders, through the view model. Both are places where a wrong number is
/// still a perfectly well-formed one, so nothing throws and nothing looks broken.
/// </summary>
public sealed class ViewModelTests
{
    private static string[] Lines(string csv) =>
        csv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void AnEmptyHistoryExportsOnlyTheHeader()
    {
        Strings.Current.SetLanguage(false);

        var lines = Lines(new MainViewModel().BuildHistoryCsv());

        Assert.Single(lines);
        Assert.Equal(Strings.Current.CsvHeader, lines[0]);
    }

    /// <summary>
    /// One row per area per run, not one per run: after exporting, the question is which areas release
    /// anything, and a per-run total cannot answer it.
    /// </summary>
    [Fact]
    public void ExportWritesOneRowPerArea()
    {
        Strings.Current.SetLanguage(false);

        var vm = new MainViewModel();
        vm.RecordClean(
            automatic: true,
            duration: TimeSpan.FromSeconds(9),
            areas: new List<(string Area, long Freed)>
            {
                ("StandbyList", 1288490189L),
                ("WorkingSet", 0L),
            });

        var lines = Lines(vm.BuildHistoryCsv());

        Assert.Equal(3, lines.Length);
        Assert.EndsWith(",StandbyList,1288490189,1.2", lines[1]);
        Assert.EndsWith(",WorkingSet,0,0", lines[2]);

        // the trigger column is translated, the area id is not
        Assert.Contains(",自动,", lines[1]);
        Assert.Contains("\"清理待机缓存\"", lines[1]);
    }

    [Fact]
    public void ExportPutsTheNewestRunFirst()
    {
        Strings.Current.SetLanguage(false);

        var vm = new MainViewModel();
        vm.RecordClean(false, TimeSpan.FromSeconds(1), new List<(string Area, long Freed)> { ("StandbyList", 1L) },
            new DateTime(2026, 1, 1, 10, 0, 0));
        vm.RecordClean(false, TimeSpan.FromSeconds(1), new List<(string Area, long Freed)> { ("RegistryCache", 2L) },
            new DateTime(2026, 1, 1, 11, 0, 0));

        var lines = Lines(vm.BuildHistoryCsv());

        Assert.Equal(3, lines.Length);
        Assert.StartsWith("2026-01-01 11:00:00", lines[1]);
        Assert.StartsWith("2026-01-01 10:00:00", lines[2]);
    }

    /// <summary>
    /// The slider's value is the stop index (0-4), not the minutes: the view model does the mapping, and the
    /// two arrays are the only place the mapping exists.
    /// </summary>
    [Fact]
    public void IntervalIndexMapsToTheFiveStops()
    {
        var vm = new MainViewModel();
        var original = Settings.AutoCleanMinutes;

        try
        {
            var expected = new[] { 0, 15, 30, 60, 120 };

            for (var index = 0; index < expected.Length; index++)
            {
                Settings.AutoCleanMinutes = expected[index];

                Assert.Equal(index, vm.AutoCleanIntervalIndex);
            }
        }
        finally
        {
            Settings.AutoCleanMinutes = original;
        }
    }

    [Fact]
    public void ThresholdIndexMapsToTheFiveStops()
    {
        var vm = new MainViewModel();
        var original = Settings.LowMemoryPercent;

        try
        {
            var expected = new[] { 0, 75, 80, 85, 90 };

            for (var index = 0; index < expected.Length; index++)
            {
                Settings.LowMemoryPercent = expected[index];

                Assert.Equal(index, vm.AutoCleanThresholdIndex);
            }
        }
        finally
        {
            Settings.LowMemoryPercent = original;
        }
    }

    /// <summary>
    /// The status line is the only place the user learns why memory changed on its own, so it has to be
    /// written in the same direction as the setting ("in use exceeds"), not as a free-memory figure.
    /// </summary>
    [Fact]
    public void TheAutomaticStatusLineIsWrittenAsUsedNotAvailable()
    {
        var vm = new MainViewModel();
        var originalMinutes = Settings.AutoCleanMinutes;
        var originalPercent = Settings.LowMemoryPercent;

        try
        {
            Settings.AutoCleanMinutes = 30;
            Settings.LowMemoryPercent = 80;

            var status = vm.AutoCleanStatus;

            Assert.Contains("占用超过 80%", status);
            Assert.Contains("30", status);
        }
        finally
        {
            Settings.AutoCleanMinutes = originalMinutes;
            Settings.LowMemoryPercent = originalPercent;
        }
    }
}
