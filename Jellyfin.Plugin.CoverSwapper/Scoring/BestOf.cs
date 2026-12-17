namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public static class BestOf
{
    /// <summary>The best percent of titles by score (at least one). Blacklisted titles never take a slot; percent 0 keeps every non-blacklisted title.</summary>
    public static IReadOnlyList<T> Select<T>(IEnumerable<T> titles, int percent, Func<T, Guid> id, Func<T, double?> score, ISet<Guid> blacklisted)
    {
        var allowed = titles.Where(t => !blacklisted.Contains(id(t))).ToList();
        if (percent <= 0)
        {
            return allowed.OrderBy(id).ToList();
        }

        var scored = allowed.Where(t => score(t) is not null).OrderByDescending(t => score(t)).ThenBy(id).ToList();
        var keep = Math.Max(1, (int)Math.Ceiling(scored.Count * Math.Min(percent, 100) / 100.0));
        return scored.Take(keep).ToList();
    }
}
