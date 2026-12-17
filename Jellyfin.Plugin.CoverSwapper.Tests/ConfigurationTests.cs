using System.Xml.Serialization;
using Jellyfin.Plugin.CoverSwapper.Configuration;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ConfigurationTests
{
    [Fact]
    public void LegacyConfigXml_LoadsAndDropsOldFields()
    {
        const string xml = "<?xml version=\"1.0\"?><PluginConfiguration><MinRating>6.5</MinRating><SkipUnrated>true</SkipUnrated><MinCriticRating>60</MinCriticRating><TopRatedCount>10</TopRatedCount><IntervalMinutes>45</IntervalMinutes></PluginConfiguration>";
        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        serializer.UnknownElement += (_, _) => { };
        var cfg = (PluginConfiguration)serializer.Deserialize(new StringReader(xml))!;
        Assert.Equal(45, cfg.IntervalMinutes);
    }

    [Fact]
    public void SavedSkipList_FromBeforeTheRename_BecomesTheBlacklist_AndIsNotWrittenBackUnderTheOldName()
    {
        var id = Guid.NewGuid();
        var xml = "<?xml version=\"1.0\"?><PluginConfiguration><Libraries><LibrarySetting><LibraryId>" + Guid.NewGuid() + "</LibraryId><ExcludedItemIds><guid>" + id + "</guid></ExcludedItemIds></LibrarySetting></Libraries></PluginConfiguration>";
        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        var cfg = (PluginConfiguration)serializer.Deserialize(new StringReader(xml))!;
        Assert.Equal(new[] { id }, cfg.Libraries[0].BlacklistedItemIds);

        var written = new StringWriter();
        serializer.Serialize(written, cfg);
        Assert.Contains("<BlacklistedItemIds>", written.ToString());
        Assert.DoesNotContain(id.ToString(), written.ToString().Split("<BlacklistedItemIds>")[0]);
        var again = (PluginConfiguration)serializer.Deserialize(new StringReader(written.ToString()))!;
        Assert.Equal(new[] { id }, again.Libraries[0].BlacklistedItemIds);
    }

    [Fact]
    public void NewLibrary_BestPercentDefaultsTo25()
        => Assert.Equal(25, new LibrarySetting().BestPercent);
}

public class PreviewSettingTests
{
    [Fact]
    public void WithPreview_CopiesAndLeavesTheOriginalAlone()
    {
        var id = Guid.NewGuid();
        var original = new LibrarySetting { LibraryId = id, BestPercent = 25, MinScore = 7, BlacklistedItemIds = { id }, UseThumbs = true };
        var copy = original.WithPreview(60, 8.5);
        Assert.Equal(60, copy.BestPercent);
        Assert.Equal(8.5, copy.MinScore);
        Assert.Equal(25, original.BestPercent);
        Assert.Equal(7, original.MinScore);
        Assert.Equal(id, copy.LibraryId);
        Assert.Equal(new[] { id }, copy.BlacklistedItemIds);
        Assert.True(copy.UseThumbs);
    }

    [Theory]
    [InlineData(null, 25)]
    [InlineData(-5, 0)]
    [InlineData(250, 100)]
    [InlineData(0, 0)]
    public void WithPreview_NullKeepsSaved_OutOfRangePercentIsClamped(int? asked, int expected)
        => Assert.Equal(expected, new LibrarySetting { BestPercent = 25 }.WithPreview(asked, null).BestPercent);

    [Theory]
    [InlineData(null, 7.0)]
    [InlineData(-1.0, 0.0)]
    [InlineData(12.0, 10.0)]
    [InlineData(6.5, 6.5)]
    public void WithPreview_MinScore_KeepsSavedWhenNull_AndIsClampedToTen(double? asked, double? expected)
        => Assert.Equal(expected, new LibrarySetting { MinScore = 7.0 }.WithPreview(null, asked).MinScore);

    [Fact]
    public void NewLibrary_HasNoMinimumScore()
        => Assert.Null(new LibrarySetting().MinScore);
}
