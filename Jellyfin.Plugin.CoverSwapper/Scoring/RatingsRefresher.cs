using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

/// <summary>Fills the AniList id map, AniList scores and TMDB ratings for the given titles: stale or missing entries only, a bounded number per run, never failing the caller.</summary>
public class RatingsRefresher
{
    public const int MaxLookupsPerRun = 2000;

    private readonly RatingCache _tmdb;
    private readonly TmdbClient _tmdbClient;
    private readonly AniListCache _aniList;
    private readonly AniListClient _aniListClient;
    private readonly AniListIdMap _map;
    private readonly ILogger<RatingsRefresher> _logger;
    private readonly TimeSpan _tmdbDelay;
    private readonly ImdbCache? _imdb;
    private readonly OmdbClient? _omdbClient;
    private readonly TimeSpan _omdbDelay;

    public RatingsRefresher(RatingCache tmdb, TmdbClient tmdbClient, AniListCache aniList, AniListClient aniListClient, AniListIdMap map, ILogger<RatingsRefresher> logger, TimeSpan? tmdbDelay = null, ImdbCache? imdb = null, OmdbClient? omdbClient = null, TimeSpan? omdbDelay = null)
    {
        _tmdb = tmdb;
        _tmdbClient = tmdbClient;
        _aniList = aniList;
        _aniListClient = aniListClient;
        _map = map;
        _logger = logger;
        _tmdbDelay = tmdbDelay ?? TimeSpan.FromMilliseconds(250);
        _imdb = imdb;
        _omdbClient = omdbClient;
        _omdbDelay = omdbDelay ?? TimeSpan.FromMilliseconds(250);
    }

    public async Task RefreshAsync(IReadOnlyList<TitleInfo> titles, string? tmdbApiKey, CancellationToken ct, string? omdbApiKey = null)
    {
        await Stage("AniList id map", () => RefreshMapAsync(titles, ct), ct).ConfigureAwait(false);
        await Stage("AniList scores", () => RefreshAniListAsync(titles, ct), ct).ConfigureAwait(false);
        await Stage("IMDb ratings", () => RefreshImdbAsync(titles, omdbApiKey, ct), ct).ConfigureAwait(false);
        await Stage("TMDB ratings", () => RefreshTmdbAsync(titles, tmdbApiKey, ct), ct).ConfigureAwait(false);
    }

    private async Task Stage(string name, Func<Task> run, CancellationToken ct)
    {
        try
        {
            await run().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Refreshing {Stage} failed; using what is cached", name);
        }

        ct.ThrowIfCancellationRequested();
    }

    private async Task RefreshMapAsync(IReadOnlyList<TitleInfo> titles, CancellationToken ct)
    {
        var needed = titles.Any(t => t.AniListId is null && (t.AniDbId is not null || t.MalId is not null));
        if (needed && _map.IsStale(DateTime.UtcNow))
        {
            await _map.RefreshAsync(ct).ConfigureAwait(false);
        }
    }

    private async Task RefreshAniListAsync(IReadOnlyList<TitleInfo> titles, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var ids = titles.Select(t => t.ResolveAniListId(_map)).OfType<int>().Distinct().Where(i => !_aniList.IsFresh(i, now)).Take(MaxLookupsPerRun).ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var found = await _aniListClient.FetchAsync(ids, ct).ConfigureAwait(false);
        foreach (var id in ids)
        {
            // An id AniList did not return is cached with no score so it is not asked again for a month.
            _aniList.Set(id, found.TryGetValue(id, out var e) ? e : new AniListEntry(null, now));
        }

        _aniList.Save();
        _logger.LogInformation("Fetched AniList scores for {Count} title(s)", ids.Count);
    }

    private async Task RefreshImdbAsync(IReadOnlyList<TitleInfo> titles, string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || _imdb is null || _omdbClient is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var todo = titles.Select(t => t.ImdbKey).OfType<string>().Distinct().Where(k => !_imdb.IsFresh(k, now)).Take(MaxLookupsPerRun).ToList();
        var done = 0;
        try
        {
            foreach (var id in todo)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    // A title OMDb has no rating for is cached with no votes so it is not asked again for a month.
                    var rating = await _omdbClient.FetchAsync(id, apiKey, ct).ConfigureAwait(false);
                    _imdb.Set(id, rating ?? new ImdbRating(0, 0, DateTime.UtcNow));
                    done++;
                }
                catch (HttpRequestException ex)
                {
                    _logger.LogWarning("OMDb lookup failed ({Status}); will retry next run", ex.StatusCode);
                }

                if (_omdbDelay > TimeSpan.Zero)
                {
                    await Task.Delay(_omdbDelay, ct).ConfigureAwait(false);
                }
            }
        }
        catch (OmdbAuthException)
        {
            _logger.LogWarning("OMDb rejected the API key; movies and shows fall back to TMDB until it is fixed");
        }
        catch (OmdbLimitException)
        {
            _logger.LogInformation("OMDb daily limit reached; the rest are fetched on the next run");
        }
        finally
        {
            if (done > 0)
            {
                _imdb.Save();
                _logger.LogInformation("Fetched IMDb ratings for {Count} title(s)", done);
            }
        }
    }

    private async Task RefreshTmdbAsync(IReadOnlyList<TitleInfo> titles, string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var todo = titles.Select(t => t.TmdbKey).OfType<string>().Distinct().Where(k => !_tmdb.IsFresh(k, now)).Take(MaxLookupsPerRun).ToList();
        var done = 0;
        try
        {
            foreach (var key in todo)
            {
                ct.ThrowIfCancellationRequested();
                var parts = key.Split(':', 2);
                try
                {
                    // A title TMDB does not know is cached with no votes so it is not asked again for a month.
                    var rating = await _tmdbClient.FetchAsync(parts[0], parts[1], apiKey, ct).ConfigureAwait(false);
                    _tmdb.Set(key, rating ?? new TmdbRating(0, 0, DateTime.UtcNow));
                    done++;
                }
                catch (HttpRequestException ex)
                {
                    _logger.LogWarning("TMDB lookup failed ({Status}); will retry next run", ex.StatusCode);
                }

                if (_tmdbDelay > TimeSpan.Zero)
                {
                    await Task.Delay(_tmdbDelay, ct).ConfigureAwait(false);
                }
            }
        }
        catch (TmdbAuthException)
        {
            _logger.LogWarning("TMDB rejected the API key; movies and shows fall back to community ratings until it is fixed");
        }
        finally
        {
            if (done > 0)
            {
                _tmdb.Save();
                _logger.LogInformation("Fetched TMDB ratings for {Count} title(s)", done);
            }
        }
    }
}
