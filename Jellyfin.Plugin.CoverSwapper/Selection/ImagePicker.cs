namespace Jellyfin.Plugin.CoverSwapper.Selection;

public static class ImagePicker
{
    public static (string? Path, int NextIndex) Pick(
        IReadOnlyList<string> candidates,
        int nextIndex,
        bool random,
        string? currentPath,
        Random rng)
    {
        if (candidates.Count == 0)
        {
            return (null, 0);
        }

        if (candidates.Count == 1)
        {
            return (candidates[0], 0);
        }

        if (random)
        {
            var pool = candidates.Where(c => !string.Equals(c, currentPath, StringComparison.Ordinal)).ToList();
            if (pool.Count == 0)
            {
                pool = candidates.ToList();
            }

            return (pool[rng.Next(pool.Count)], nextIndex);
        }

        var i = ((nextIndex % candidates.Count) + candidates.Count) % candidates.Count;
        return (candidates[i], (i + 1) % candidates.Count);
    }
}
