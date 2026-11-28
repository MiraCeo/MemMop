using MemMop.ViewModel;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// The bucketing behind the statistics line. Its reason for existing is the rule that a bucket with a real
/// swing reports the extreme rather than the mean: averaging is how a six-percent clean becomes a
/// three-percent one, and then a one-percent one in a wider window.
/// </summary>
/// <remarks>
/// Two facts the tests have to respect. <see cref="MainViewModel.ChartValues"/> carries <em>bytes of memory
/// in use</em>, not a percentage - the chart divides by <see cref="MainViewModel.ChartMaximum"/>, which is
/// how a fixed axis of "the whole machine" turns the line's height into the share in use. And the bucket
/// values are cast to long, so a mean that lands on 80 GB can come back as one byte less.
///
/// RefreshChart reads the clock itself, so no reading here sits on a bucket boundary: every series starts
/// half a bucket in, which leaves the milliseconds between the test's clock reading and the view model's
/// unable to move a reading into the neighbouring bucket.
/// </remarks>
public sealed class ChartTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    /// <summary>How far a bucket may sit from the value it is meant to carry: truncation, not composition.</summary>
    private const long Slop = Gigabyte / 1000;

    /// <summary>Every reading adds up to 100 GB, so a percentage is a byte count.</summary>
    private static void Add(MainViewModel vm, DateTime at, double percentUsed) =>
        vm.SampleMemory(
            (long)(percentUsed * Gigabyte),
            15 * Gigabyte,
            (long)((85 - percentUsed) * Gigabyte),
            at);

    /// <summary>Fills a stretch of the window with two-second readings, half a bucket off the boundaries.</summary>
    private static void Fill(MainViewModel vm, DateTime now, double fromSecondsAgo, double toSecondsAgo, double percentUsed)
    {
        for (var ago = fromSecondsAgo; ago >= toSecondsAgo; ago -= 2)
            Add(vm, now.AddSeconds(-ago), percentUsed);
    }

    /// <summary>
    /// Fills the whole window and steps the value partway through, at a point inside a bucket rather than on
    /// a boundary. A step that lands on a boundary puts the two plateaus in different buckets, where each
    /// bucket is a pure mean and the swing rule is never consulted - the test would pass without the rule.
    /// </summary>
    /// <param name="vm">The view model.</param>
    /// <param name="now">The clock the offsets are measured from.</param>
    /// <param name="stepAtSecondsAgo">Where the value changes; the bucket holding it must see both sides.</param>
    /// <param name="before">The value used before the step.</param>
    /// <param name="after">The value used from the step on.</param>
    private static void FillWithStep(MainViewModel vm, DateTime now, double stepAtSecondsAgo, double before, double after)
    {
        for (var ago = 297.5; ago >= 2.5; ago -= 2)
            Add(vm, now.AddSeconds(-ago), ago > stepAtSecondsAgo ? before : after);
    }

    private static long[] Values(MainViewModel vm) =>
        vm.ChartValues.Length == 0
            ? Array.Empty<long>()
            : vm.ChartValues.Split(',').Select(long.Parse).ToArray();

    private static bool Is(long value, double percentUsed) =>
        Math.Abs(value - (percentUsed * Gigabyte)) <= Slop;

    private static string Show(long[] values) =>
        string.Join(" ", values.Select(value => Math.Round(value / (double)Gigabyte, 2) + "G"));

    [Fact]
    public void AQuietSeriesIsDrawnAsItsMean()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        Fill(vm, now, 297.5, 2.5, 80);

        var values = Values(vm);

        Assert.True(values.Length > 50, $"only {values.Length} points");
        Assert.True(values.All(value => Is(value, 80)), "a quiet bucket drifted: " + Show(values));
    }

    /// <summary>
    /// The regression this class exists for. A fall from 80 to 74 spans at most one bucket; averaging that
    /// bucket would put a value in between, and the chart would draw a six-percent clean as a three-percent
    /// one. Every bucket has to read one plateau or the other, never the space between them.
    /// </summary>
    [Fact]
    public void AFallIsNeverDrawnAsAHalfwayValue()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        FillWithStep(vm, now, stepAtSecondsAgo: 200, before: 80, after: 74);

        var values = Values(vm);

        Assert.True(values.Length > 50, $"only {values.Length} points");
        Assert.True(
            values.All(value => Is(value, 80) || Is(value, 74)),
            "a bucket reported a value between the plateaus: " + Show(values));
        Assert.True(Is(values.Min(), 74), "the trough was not reached: " + Show(values));
        Assert.True(Is(values.Max(), 80), "the plateau was not reached: " + Show(values));
    }

    /// <summary>A rise keeps its peak for the same reason: the spike is the part worth seeing.</summary>
    [Fact]
    public void ARiseIsDrawnAtItsPeak()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        FillWithStep(vm, now, stepAtSecondsAgo: 200, before: 70, after: 76);

        var values = Values(vm);

        Assert.True(
            values.All(value => Is(value, 70) || Is(value, 76)),
            "a bucket reported a value between the plateaus: " + Show(values));
        Assert.True(Is(values.Max(), 76), "the peak was not reached: " + Show(values));
    }

    /// <summary>
    /// A dip that comes back within one bucket ends where it started, so the direction cannot choose the
    /// extreme - the one further from the mean has to, and the dip is the deeper side.
    /// </summary>
    [Fact]
    public void ADipThatComesBackIsStillVisible()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        Fill(vm, now, 297.5, 202.5, 80);
        Add(vm, now.AddSeconds(-197.5), 74);
        Add(vm, now.AddSeconds(-195.5), 74);
        Fill(vm, now, 193.5, 2.5, 80);

        var values = Values(vm);

        Assert.True(
            values.All(value => Is(value, 80) || Is(value, 74)),
            "the dip was averaged away: " + Show(values));
        Assert.True(Is(values.Min(), 74), "the dip did not reach its depth: " + Show(values));
    }

    /// <summary>
    /// A bucket with no readings repeats the one before it. A zero in the gap would drop the line to the
    /// floor for a single point, which reads as a measurement that never happened.
    /// </summary>
    [Fact]
    public void AGapKeepsTheLineFlatInsteadOfDroppingToZero()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        Fill(vm, now, 297.5, 197.5, 80);   // readings only in the older half of the window

        var values = Values(vm);

        Assert.True(values.Length > 50, $"only {values.Length} points");
        Assert.True(values.All(value => Is(value, 80)), "the gap punched a hole: " + Show(values));
    }

    [Fact]
    public void NoReadingsMeansNoSeries()
    {
        var vm = new MainViewModel();

        vm.RefreshChart();

        Assert.Equal(string.Empty, vm.ChartValues);
        Assert.Equal(0, vm.ChartMaximum);
        Assert.Equal(0, vm.ChartSpanSeconds);
    }

    /// <summary>
    /// A line needs two buckets to have a slope, so one bucket of readings is reported as no series. That is
    /// what the chart shows for the first seconds after the program starts - and "no series" has to hide the
    /// chart, not merely leave it blank, or the window shows an empty plot where the "sampling" note belongs.
    /// </summary>
    [Fact]
    public void OneBucketOfReadingsIsNotEnoughToDraw()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        Add(vm, now.AddSeconds(-3), 80);
        Add(vm, now.AddSeconds(-1), 80);

        Assert.Equal(string.Empty, vm.ChartValues);
        Assert.False(vm.HasChartData);
    }

    /// <summary>
    /// The axis is the whole machine, taken from the newest reading - the only one that also knows the
    /// total. Without it the line's height would mean nothing.
    /// </summary>
    [Fact]
    public void TheAxisMaximumIsTheNewestReading()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        Fill(vm, now, 297.5, 2.5, 80);

        Assert.Equal(100 * Gigabyte, vm.ChartMaximum);
    }

    /// <summary>
    /// The span says how much of the window the line covers, one unit per bucket. The hover readout turns a
    /// point's position into a time with it, so a wrong span names the wrong minute.
    /// </summary>
    [Fact]
    public void TheSpanIsTheBucketsActuallyCovered()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        Fill(vm, now, 297.5, 2.5, 80);

        var values = Values(vm);

        Assert.Equal(values.Length * 5, vm.ChartSpanSeconds);
    }

    /// <summary>
    /// Each window brings its own bucket width, so a shorter one draws fewer, wider points rather than the
    /// same series relabelled.
    /// </summary>
    [Fact]
    public void AShorterWindowDrawsFewerPoints()
    {
        var vm = new MainViewModel();
        var now = DateTime.Now;

        Fill(vm, now, 297.5, 2.5, 80);

        var fiveMinutes = Values(vm).Length;

        vm.ChartWindowIndex = 0;   // one minute, two-second buckets

        var oneMinute = Values(vm);

        Assert.True(oneMinute.Length < fiveMinutes, $"{oneMinute.Length} vs {fiveMinutes}");
        Assert.True(oneMinute.All(value => Is(value, 80)), "the short window distorted the line: " + Show(oneMinute));
    }
}
