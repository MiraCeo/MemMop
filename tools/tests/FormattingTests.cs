using MemMop.Core;
using Xunit;

namespace MemMop.Tests;

/// <summary>
/// Formatting is where the project's first rule is cashed in: a number that is shown has to be the number
/// that was measured. The old size formatter divided everything into GB, so an area that released 12 MB
/// reported "0 GB" - a real release displayed as nothing.
/// </summary>
public sealed class FormattingTests
{
    private const long Megabyte = 1024L * 1024;
    private const long Gigabyte = 1024L * 1024 * 1024;

    [Fact]
    public void UnderAGigabyteStaysInMegabytes()
    {
        Assert.Equal("12 MB", Strings.Size(12 * Megabyte));
        Assert.Equal("512 MB", Strings.Size(512 * Megabyte));
    }

    [Fact]
    public void ZeroDoesNotBecomeAGigabyte()
    {
        Assert.Equal("0 MB", Strings.Size(0));
    }

    [Fact]
    public void ExactlyOneGigabyteIsOneGigabyte()
    {
        Assert.Equal("1 GB", Strings.Size(Gigabyte));
    }

    [Fact]
    public void OneAndAHalfGigabytesKeepsOneDecimal()
    {
        Assert.Equal("1.5 GB", Strings.Size(Gigabyte + 512 * Megabyte));
    }

    /// <summary>
    /// The comma-decimal locales are the ones that would turn "1.5 GB" into "1,5 GB" and then break the CSV,
    /// which is why the formatter names InvariantCulture explicitly.
    /// </summary>
    [Fact]
    public void TheDecimalSeparatorDoesNotFollowTheSystemLocale()
    {
        var original = System.Globalization.CultureInfo.CurrentCulture;

        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

            Assert.Equal("1.5 GB", Strings.Size(Gigabyte + 512 * Megabyte));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    /// The export carries the translated title and the stable name side by side. The title is a translation,
    /// so a spreadsheet that groups by it splits one area into two rows the moment the user switches
    /// language; the stable name is the same in both.
    /// </summary>
    [Fact]
    public void TheCsvHeaderNamesTheStableIdBesideTheTitle()
    {
        try
        {
            Strings.Current.SetLanguage(false);
            Assert.Equal("时间,触发,区域,区域ID,释放字节,释放GB", Strings.Current.CsvHeader);

            Strings.Current.SetLanguage(true);
            Assert.Equal("time,trigger,area,area id,bytes,gb", Strings.Current.CsvHeader);
        }
        finally
        {
            Strings.Current.SetLanguage(false);
        }
    }

    [Fact]
    public void EveryAreaHasATitleAndACostInBothLanguages()
    {
        try
        {
            foreach (var english in new[] { false, true })
            {
                Strings.Current.SetLanguage(english);

                Assert.Equal(7, Strings.Current.Areas.Count);

                foreach (var (title, risk) in Strings.Current.Areas)
                {
                    Assert.False(string.IsNullOrWhiteSpace(title));
                    Assert.False(string.IsNullOrWhiteSpace(risk));
                }
            }
        }
        finally
        {
            Strings.Current.SetLanguage(false);
        }
    }
}
