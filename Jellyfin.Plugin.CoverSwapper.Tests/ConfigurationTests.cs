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
