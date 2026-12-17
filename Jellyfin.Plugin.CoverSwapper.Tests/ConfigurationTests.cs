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
    public void NewLibrary_BestPercentDefaultsTo25()
        => Assert.Equal(25, new LibrarySetting().BestPercent);
}

public class PreviewSettingTests
{
    [Fact]
    public void WithBestPercent_CopiesAndLeavesTheOriginalAlone()
    {
        var id = Guid.NewGuid();
        var original = new LibrarySetting { LibraryId = id, BestPercent = 25, ExcludedItemIds = { id }, UseThumbs = true };
        var copy = original.WithBestPercent(60);
        Assert.Equal(60, copy.BestPercent);
        Assert.Equal(25, original.BestPercent);
        Assert.Equal(id, copy.LibraryId);
        Assert.Equal(new[] { id }, copy.ExcludedItemIds);
        Assert.True(copy.UseThumbs);
    }

    [Theory]
    [InlineData(null, 25)]
    [InlineData(-5, 0)]
    [InlineData(250, 100)]
    [InlineData(0, 0)]
    public void WithBestPercent_NullKeepsSaved_OutOfRangeIsClamped(int? asked, int expected)
        => Assert.Equal(expected, new LibrarySetting { BestPercent = 25 }.WithBestPercent(asked).BestPercent);
}
