namespace Jellyfin.Plugin.CoverSwapper.Services;

/// <summary>The libraries whose covers changed recently, so the web client script can ask "what changed since?" when it has no live connection to listen on.</summary>
public static class SwapLog
{
    private static readonly object Gate = new();
    private static readonly List<(long Stamp, Guid[] Ids)> Entries = new();

    public static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public static void Record(IReadOnlyCollection<Guid> ids)
    {
        lock (Gate)
        {
            Entries.Add((Now(), ids.ToArray()));
            if (Entries.Count > 50)
            {
                Entries.RemoveRange(0, Entries.Count - 50);
            }
        }
    }

    public static Guid[] Since(long stamp)
    {
        lock (Gate)
        {
            return Entries.Where(e => e.Stamp > stamp).SelectMany(e => e.Ids).Distinct().ToArray();
        }
    }
}
