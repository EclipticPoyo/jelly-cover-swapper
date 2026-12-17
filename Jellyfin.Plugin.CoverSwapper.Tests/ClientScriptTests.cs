using System.Reflection;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ClientScriptTests
{
    [Fact]
    public void ClientScript_IsEmbedded()
    {
        var asm = typeof(Plugin).Assembly;
        using var s = asm.GetManifestResourceStream("Jellyfin.Plugin.CoverSwapper.Configuration.clientScript.js");
        Assert.NotNull(s);
        using var r = new StreamReader(s!);
        Assert.Contains("LibraryChanged", r.ReadToEnd());
    }
}
