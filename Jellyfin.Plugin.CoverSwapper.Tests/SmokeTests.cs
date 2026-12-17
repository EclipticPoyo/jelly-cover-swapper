using Jellyfin.Plugin.CoverSwapper.Configuration;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ConfigDefaultsTests
{
    [Fact]
    public void Defaults_Are30Minutes_NoLibraries()
    {
        var c = new PluginConfiguration();
        Assert.Equal(30, c.IntervalMinutes);
        Assert.Empty(c.Libraries);
    }
}
