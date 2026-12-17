# Title Choosing Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Artwork mode draws covers only from each library's best X% of titles, ranked by AniList (anime), TMDB (movies/shows) or community rating, picking one title at a time.

**Architecture:** Pure scoring and ranking functions (unit-tested) sit under `Scoring/`; disk-cached TMDB and AniList lookups are filled by a bounded refresher before each rotation; `ContentArtworkSource` turns Jellyfin items into plain `TitleInfo` records, then ranks, filters images and returns one candidate path per title.

**Tech Stack:** C# net10.0, Jellyfin.Controller 12.4.0, SkiaSharp 3.119.4 (`SKCodec` for image headers), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-17-title-choosing-design.md`

## Global Constraints

- Branch `title-choosing` (from v0.3.6.0). Work natively, no subagents. Do not release, push or merge; a release needs the owner's go-ahead.
- Run dotnet with `export PATH="$PATH:/c/Program Files/dotnet"`; tests: `dotnet test Jellyfin.Plugin.CoverSwapper.Tests`. No Python on the machine (use node/sed).
- Commits: repo-local git identity; never use the owner's email; end messages with `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`.
- Score is 0-10 per title, first match wins: (1) anime: AniList `averageScore/10` as is, no vote weighting; (2) movie/series with TMDB id: Bayesian average of `vote_average`/`vote_count`, prior mean 6.5, prior weight 500; (3) Jellyfin community rating as is; (4) unscored. Then +1.0 (cap 10) if any user favourited the title; a favourited unscored title scores 6.5 + 1.0.
- `LibrarySetting.BestPercent` int, default 25, 0 = off, 1-100. Keep top `ceil(count * X / 100)` titles, at least 1. Unscored titles are excluded while X is on; with X off every non-skipped title is used. Skip-listed titles are removed before ranking.
- Ranking runs over titles that are scored and have at least one usable image.
- Usable image: one of the library's chosen types, file exists, header readable; backdrops and thumbs at least 1280 wide and wider than tall; posters and banners at least 600 wide. Read the header only (`SKCodec`).
- AniDB to AniList map: `https://raw.githubusercontent.com/Fribb/anime-lists/master/anime-list-full.json` (fields `anidb_id`, `anilist_id`, `mal_id`), trimmed copy on disk, refresh every 30 days, only when a library has an item with an AniDB id. AniList GraphQL `https://graphql.anilist.co`, no key, `id_in` batches of 50, fields `id averageScore idMal`. At most 400 lookups per run, cached 30 days. Never guess an anime by name.
- Candidates: one path per title, ordered by title id, the image chosen at random among that title's usable images per call. The 200-image cap is removed.
- Only TMDB ids, AniList ids and the owner's TMDB key leave the server. TMDB or AniList outages use the cache and never fail a rotation. Music code is left alone.

## Review Focus

- A library with fewer than 4 titles at 25% still yields at least one title (Task 2).
- All titles unscored while Best X% is on yields no candidates and the rotator leaves the current cover untouched (Task 4).
- A TMDB or AniList outage, bad key or missing id map during refresh logs and continues; rotation still runs (Task 3).
- Saved settings from v0.3.6.0 (with `MinRating`, `TopRatedCount`, etc.) load without error and the old fields vanish (Task 1).
- Random mode never repeats the same title back to back, and a corrupt, missing or undersized image never takes a ranking slot or crashes candidates (Task 4).

---

### Task 1: Clear the old filters, add `BestPercent`, fix the Thumbs checkbox

**Files:**
- Modify: `Jellyfin.Plugin.CoverSwapper/Configuration/PluginConfiguration.cs`
- Modify: `Jellyfin.Plugin.CoverSwapper/Sources/ContentArtworkSource.cs`
- Modify: `Jellyfin.Plugin.CoverSwapper/Api/TitlesController.cs` (only if it stops compiling)
- Modify: `Jellyfin.Plugin.CoverSwapper/Configuration/configPage.html`
- Modify: `Jellyfin.Plugin.CoverSwapper.Tests/TitleFilterTests.cs`
- Create: `Jellyfin.Plugin.CoverSwapper.Tests/ConfigurationTests.cs`

**Interfaces:**
- Produces: `LibrarySetting.BestPercent` (`int`, default 25); `ContentArtworkSource.IsAllowed(LibrarySetting library, Guid itemId) -> bool` (not in `ExcludedItemIds`). `PluginConfiguration` no longer has `MinRating`, `SkipUnrated`, `MinCriticRating`, `TopRatedCount`.

- [ ] **Step 1: Write failing tests** in `ConfigurationTests.cs`: `LegacyConfigXml_LoadsAndDropsOldFields` deserializes a `PluginConfiguration` with `System.Xml.Serialization.XmlSerializer` from XML containing `<MinRating>6.5</MinRating><SkipUnrated>true</SkipUnrated><MinCriticRating>60</MinCriticRating><TopRatedCount>10</TopRatedCount><IntervalMinutes>45</IntervalMinutes>` and asserts `IntervalMinutes == 45` without throwing; `NewLibrary_BestPercentDefaultsTo25` asserts `new LibrarySetting().BestPercent == 25`. Reduce `TitleFilterTests.cs` to `ExcludedTitle_IsNotAllowed` and `NormalTitle_IsAllowed` against `IsAllowed(library, id)`.
- [ ] **Step 2: Run** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests --filter "ConfigurationTests|TitleFilterTests"`. Expected: compile FAIL (`BestPercent`, `IsAllowed` signature).
- [ ] **Step 3: Implement.** In `PluginConfiguration.cs` delete the four global fields and add `public int BestPercent { get; set; } = 25;` to `LibrarySetting`. In `ContentArtworkSource.cs` delete `PassesRatings`, `TopRated`, `SelectPool`, `SkipListView`, change `IsAllowed` to the new signature, make `GetCandidates` and `GetTitles` use only `IsAllowed` (GetTitles keeps returning `(Guid Id, string Name, float? Rating)` for now; Task 9 replaces it).
- [ ] **Step 4: Fix the Thumbs bug in `configPage.html`.** The "Thumbs" checkbox class `csThumbs` collides with the uploaded-image thumbnails div `.csThumbs`, so `UseThumbs` is read from the wrong element and never saves. Rename the checkbox class to `csUseThumbs` in `check('csThumbs', 'Thumbs', ...)` and in the save mapping `UseThumbs: d.querySelector('.csUseThumbs').checked`; check the load/sync code for other `.csThumbs` uses meant for the checkbox. Remove the whole "Skip low-rated titles" card (`#csFilter`) and the matching load (`csMinRating`, `csSkipUnrated`, `csMinCritic`, `csTopCount`) and save lines; add `BestPercent: o.BestPercent == null ? 25 : o.BestPercent` to the saved library object for now (the input arrives in Task 10).
- [ ] **Step 5: Run** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests`. Expected: all PASS. Also extract the page's inline `<script>` body to the scratchpad and run `node --check` on it. Expected: no syntax errors.
- [ ] **Step 6: Commit** `refactor: remove rating filters, add BestPercent, fix Thumbs checkbox`.

---

### Task 2: Scoring maths and Best X% ranking

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Scoring/TitleScore.cs`, `Jellyfin.Plugin.CoverSwapper/Scoring/BestOf.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/TitleScoreTests.cs`, `Jellyfin.Plugin.CoverSwapper.Tests/BestOfTests.cs`

**Interfaces:**
- Produces: `record TmdbRating(double Average, int Votes, DateTime Fetched)`; `static class TitleScore` with consts `TmdbPriorMean = 6.5`, `TmdbPriorVotes = 500`, `FavouriteBonus = 1.0` and `static double? Compute(double? aniList, TmdbRating? tmdb, float? community, bool favourite)` (`aniList` already on 0-10, caller divides `averageScore` by 10).
- Produces: `static class BestOf` with `static IReadOnlyList<T> Select<T>(IEnumerable<T> titles, int percent, Func<T, Guid> id, Func<T, double?> score, ISet<Guid> excluded)`; callers pass only titles that already have a usable image; returns the kept titles best-first.

- [ ] **Step 1: Write failing tests.**
  - `TitleScoreTests` (assert with precision 3): `AniList_IsUsedAsIs_AheadOfTmdbAndCommunity` (`Compute(8.4, T(7,100000), 5f, false) == 8.4`); `Tmdb_FewVotesPullTowardPrior` (`T(9.2, 12)` lands in 6.5-6.8, `T(8.6, 500_000)` in 8.59-8.6); `Tmdb_ZeroVotes_FallsToCommunity` (`Compute(null, T(0,0), 7.4f, false) == 7.4`); `Community_UsedWhenNothingElse`; `Nothing_IsNull`; `Favourite_AddsOne_CapsAtTen_RescuesUnscored` (7.4 to 8.4; 9.8 to 10; nothing to 7.5).
  - `BestOfTests` (local `record Item(Guid Id, double? Score)`): `Percent25Of8_Keeps2` (the two highest); `FewTitles_StillKeepsOne` (3 titles and 1 title at 25% each keep 1); `Excluded_AreRemovedBeforeRanking` (excluded top title; 4 remaining at 25% keep the old second-best); `Unscored_DroppedWhenOn_KeptWhenOff` (percent 0 returns every non-excluded title, nulls included); `Percent100_KeepsAllScored`; `Empty_ReturnsEmpty`; `EqualScores_BreakTiesByIdSoResultIsStable`.
- [ ] **Step 2: Run** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests --filter "TitleScoreTests|BestOfTests"`. Expected: compile FAIL.
- [ ] **Step 3: Implement.** `TitleScore.Compute` follows the Global Constraints order (Bayesian average is `(votes*avg + 500*6.5) / (votes + 500)`). `BestOf.Select`: drop excluded; if `percent <= 0` return the rest in id order; else drop null scores, order by score desc then id, `Take(max(1, ceil(count*percent/100.0)))`, percent clamped to 100.
- [ ] **Step 4: Run** the same filter. Expected: PASS.
- [ ] **Step 5: Commit** `feat: title score maths and best-percent ranking`.

---

### Task 3: TMDB and AniList lookups with the refresher

**Files:**
- Create: `Scoring/TmdbClient.cs`, `Scoring/RatingCache.cs` (port from branch `smart-score` with `git show smart-score:Jellyfin.Plugin.CoverSwapper/<path>`; reuse `TmdbRating` from Task 2), `Scoring/AniListIdMap.cs`, `Scoring/AniListClient.cs`, `Scoring/AniListCache.cs`, `Scoring/TitleInfo.cs`, `Scoring/RatingsRefresher.cs` (all under `Jellyfin.Plugin.CoverSwapper/`)
- Modify: `Configuration/PluginConfiguration.cs` (add `TmdbApiKey`, `string?`)
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/TmdbTests.cs`, `AniListIdMapTests.cs`, `AniListTests.cs`, `RatingsRefresherTests.cs`

**Interfaces:**
- Consumes: `TmdbRating` (Task 2).
- Produces:
  - `TmdbClient(HttpClient)`: `Task<TmdbRating?> FetchAsync(string kind, string tmdbId, string apiKey, CancellationToken ct)` (`kind` is `"movie"` or `"tv"`; null on 404; throws `TmdbAuthException` on 401).
  - `RatingCache(string dataFolder)`: `static string Key(string kind, string tmdbId)`, `TmdbRating? Get(string)`, `bool IsFresh(string, DateTime now)`, `void Set(string, TmdbRating)`, `void Save()`, `static readonly TimeSpan MaxAge` (30 days).
  - `AniListIdMap(string dataFolder, HttpClient http)`: `int? Resolve(int? anidbId, int? malId)` (AniDB first, then MAL; null if unmapped or not loaded), `bool IsStale(DateTime now)` (missing or older than 30 days), `Task RefreshAsync(CancellationToken ct)` (download, keep only entries with `anilist_id`, save `anilist-map.json` via temp file + move; on failure keep the old file and rethrow `HttpRequestException`).
  - `record AniListEntry(double? Score, DateTime Fetched)` (score already 0-10); `AniListClient(HttpClient)`: `Task<IReadOnlyDictionary<int, AniListEntry>> FetchAsync(IReadOnlyList<int> aniListIds, CancellationToken ct)` (GraphQL `Page(perPage: 50) { media(id_in: $ids, type: ANIME) { id averageScore idMal } }`, at most 50 ids per request, missing ids absent, throws `HttpRequestException` on non-success); `AniListCache(string dataFolder)`: `AniListEntry? Get(int)`, `bool IsFresh(int, DateTime)`, `void Set(int, AniListEntry)`, `void Save()` (`anilist-scores.json`, 30 days).
  - `enum TitleKind { Movie, Series, Other }`; `record TitleInfo(Guid Id, string Name, TitleKind Kind, int? AniListId, int? AniDbId, int? MalId, string? TmdbId, float? CommunityRating, bool IsFavourite, IReadOnlyDictionary<ImageType, IReadOnlyList<string>> Images)` (`ImageType` from `MediaBrowser.Model.Entities`) with `int? ResolveAniListId(AniListIdMap map)` (`AniListId ?? map.Resolve(AniDbId, MalId)`) and `string? TmdbKey` (`RatingCache.Key("movie"|"tv", TmdbId)` for Movie/Series with a TMDB id, else null).
  - `RatingsRefresher(RatingCache, TmdbClient, AniListCache, AniListClient, AniListIdMap, ILogger<RatingsRefresher>)`: `Task RefreshAsync(IReadOnlyList<TitleInfo> titles, string? tmdbApiKey, CancellationToken ct)`; const `MaxLookupsPerRun = 400`; never throws except `OperationCanceledException`.

- [ ] **Step 1: Write failing tests** (fake `HttpMessageHandler`s, temp folder per test).
  - `TmdbTests`: 200, 404 and 401 responses; v3 key goes in the query string, an `eyJ...` token in the Bearer header; cache round-trips through `Save` into a new instance; `IsFresh` false after 31 days; a corrupt cache file loads as empty.
  - `AniListIdMapTests` (served JSON `[{"anidb_id":1,"anilist_id":10,"mal_id":100},{"anidb_id":2,"mal_id":200},{"mal_id":300,"anilist_id":30}]`): `Resolve(1,null)==10`; `Resolve(2,null)==null`; `Resolve(null,300)==30`; `Resolve(999,null)==null`; AniDB match wins over MAL; `IsStale` true before refresh, false after, true for a file 31 days old (`File.SetLastWriteTimeUtc`); a failed refresh keeps the previous map; a new instance reads the saved file.
  - `AniListTests`: request body contains `id_in` and the ids; `averageScore: 84` becomes 8.4; `averageScore: null` becomes a null-score entry; 120 ids go out as 50 + 50 + 20; a 500 throws `HttpRequestException`; cache round-trip, 31-day staleness, corrupt file loads empty.
  - `RatingsRefresherTests`: a stale TMDB entry is fetched and cached, a fresh one is not re-fetched; blank key makes no TMDB call; `TmdbAuthException` stops TMDB, logs once, AniList still runs; one TMDB `HttpRequestException` leaves that title uncached and does not stop the rest; a 404 is cached as `TmdbRating(0,0,now)`; an anime with only an AniDB id refreshes the stale map, then fetches the resolved id in one batch and caches the score; no AniDB ids among the titles means the map is never downloaded; AniList outage and map-download failure each log and leave the existing cache intact and the call completes; with more than 400 stale titles only 400 TMDB lookups and at most 400 AniList ids are requested.
- [ ] **Step 2: Run** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests --filter "TmdbTests|AniListIdMapTests|AniListTests|RatingsRefresherTests"`. Expected: compile FAIL.
- [ ] **Step 3: Implement.** Port the TMDB files and add `TmdbApiKey`. `AniListIdMap` parses the roughly 7.5 MB JSON with a streaming `JsonDocument`/reader into AniDB and MAL dictionaries and persists the trimmed pairs. `RatingsRefresher` is based on the branch's file (250 ms delay between TMDB calls, none when no call was made); wrap each stage (map, AniList, TMDB) separately so one failing never skips the next.
- [ ] **Step 4: Run** the same filter. Expected: PASS.
- [ ] **Step 5: Commit** `feat: TMDB and AniList lookups and refresher`.

---

### Task 4: Usable images and title-first candidates

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Images/ImageUsability.cs`, `Jellyfin.Plugin.CoverSwapper/Scoring/TitleScorer.cs`, `Jellyfin.Plugin.CoverSwapper/Sources/CandidateBuilder.cs`
- Modify: `Sources/ContentArtworkSource.cs`, `Api/TitlesController.cs`
- Test: `ImageUsabilityTests.cs`, `TitleScorerTests.cs`, `CandidateTests.cs` (delete `TitleFilterTests.cs` and any `Spread` tests; the 200-image cap goes)

**Interfaces:**
- Consumes: `TitleScore.Compute`, `BestOf.Select`, `TitleInfo`, `RatingCache`, `AniListCache`, `AniListIdMap` (Tasks 2-3).
- Produces:
  - `ImageUsability.IsUsable(string path, ImageType type) -> bool` (false for missing file, unreadable header, too small; never throws) and `ReadSize(string path) -> (int Width, int Height)?` via `SKCodec.Create(path)?.Info`.
  - `TitleScorer(RatingCache, AniListCache, AniListIdMap)`: `double? Score(TitleInfo t)` using cached values only, never HTTP.
  - `CandidateBuilder.Build(IReadOnlyList<TitleInfo> titles, LibrarySetting library, Func<TitleInfo, double?> score, Func<string, ImageType, bool> usable, Random rng) -> IReadOnlyList<string>` and `CandidateBuilder.Overview(titles, library, score, usable) -> IReadOnlyList<(TitleInfo Title, double? Score, bool InBest)>`.
  - `ContentArtworkSource(ILibraryManager, Func<PluginConfiguration>, TitleScorer, Func<BaseItem, bool> isFavourite)`; `IReadOnlyList<TitleInfo> LibraryTitles(Guid libraryId)` (public; provider ids `AniList`, `AniDB`, `MyAnimeList` via `GetProviderId`, TMDB via `MetadataProvider.Tmdb`, images via `GetImages(type)` limited to existing files); `GetCandidates(LibrarySetting)`; `GetTitles(Guid) -> (Guid Id, string Name, double? Score, bool InBest)` for every title by name, skip-listed included with `InBest` false. `GET CoverSwapper/Titles/{libraryId}` returns `{ id, name, score, inBest }`.

- [ ] **Step 1: Write failing tests.**
  - `ImageUsabilityTests` (PNGs generated with SkiaSharp): 1920x1080 backdrop usable; 1279x720 backdrop not; 1280x1280 backdrop not (not wider than tall); 1280x720 thumb usable; 600x900 poster usable; 599x900 poster not; 600x200 banner usable; missing file false; a text file named `x.jpg` false.
  - `TitleScorerTests`: anime with AniList id and cached 8.4 scores 8.4; anime with only an AniDB id uses the map; anime with a null AniList score falls to TMDB then community; movie with cached TMDB rating is Bayesian; series with no data uses community; favourite adds 1.
  - `CandidateTests` (fake `usable`, fixed `Random`): one path per title (a title with ten usable backdrops contributes exactly one; list is the same two titles in id order on every call); order is by title id; 25% of 8 titles returns only the 2 best; BestPercent 0 returns all non-skipped titles including unscored; a skip-listed top title takes no slot; a title whose only images fail `usable` is not ranked and does not displace a lower title; all titles unscored at 25% returns an empty list; the title owning `library.LastImagePath` is represented by that exact path (so random mode never repeats it, and a single title stays put); `Overview` marks `InBest` for kept titles only and lists the rest with `InBest == false`.
- [ ] **Step 2: Run** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests --filter "ImageUsabilityTests|TitleScorerTests|CandidateTests"`. Expected: compile FAIL.
- [ ] **Step 3: Implement.** Size floors from Global Constraints (`Primary` and `Banner`: width at least 600; `Backdrop` and `Thumb`: width at least 1280 and wider than tall; other types false). Candidate pipeline: titles with at least one usable image of `TypesFor(library)` (none chosen means no candidates), scored by `TitleScorer`, `BestOf.Select(..., library.BestPercent, ..., excluded)`, ordered by title id, one random usable image each (with the `LastImagePath` rule above). `ImagePicker` is unchanged.
- [ ] **Step 4: Run** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests`. Expected: all PASS (existing `RotateCoversTaskTests` already prove an empty candidate list leaves the cover alone; add one assertion there if they do not).
- [ ] **Step 5: Commit** `feat: pick covers title-first from the best X% of titles`.

---

### Task 5: Settings page and wiring

**Files:**
- Modify: `Configuration/configPage.html`, `PluginServiceRegistrator.cs`, `Tasks/RotateCoversTask.cs`, `Jellyfin.Plugin.CoverSwapper.Tests/RotateCoversTaskTests.cs` (only if the constructor change requires it)

**Interfaces:**
- Consumes: `GET CoverSwapper/Titles/{libraryId}` rows `{ id, name, score, inBest }`; `LibrarySetting.BestPercent`; `PluginConfiguration.TmdbApiKey`; everything from Tasks 2-4.
- Produces: `RotateCoversTask(CoverRotator, ImageStore, RatingsRefresher, ContentArtworkSource, ILogger<RotateCoversTask>)`.

- [ ] **Step 1: Page.**
  - A "Ratings" card where the removed filter card was: password-style input `#csTmdbKey` (label "TMDB API key (optional)") with the text "Anime are scored from AniList and need no key. Movies and shows use TMDB when a key is given, otherwise Jellyfin's community rating." Load and save `TmdbApiKey` (blank saves null).
  - In each artwork-mode library card, near "Images to use": number input `.csBest` (1-100, label "Use the best this % of titles (0 = all)") with "Each library draws covers only from its top-scored titles. Titles without a score are left out while this is on." Load from `s.BestPercent` (25 when absent), save `BestPercent` clamped to 0-100 (blank = 25).
  - Skip-list rows show the score (`t.score == null ? 'unscored' : t.score.toFixed(1)`) and a "best X%" marker when `t.inBest`; helper text says the list reflects saved settings (save, then reopen).
  - Improvements (page-only, no new API): (1) rewrite the intro line to say artwork-mode libraries draw covers from their best-scored titles and uploaded-image libraries rotate their uploads; (2) hide the Best X% input and skip list when the library source is Uploaded images (extend `syncCard`); (3) skip list gets a sort toggle ("By score" default, "By name") and a "Best only" filter checkbox, plus a summary line such as "12 of 48 titles are in the best 25%" computed from the rows; (4) the list reloads itself after a successful Save if it is open, so "save, then reopen" is no longer needed; (5) rows that are skipped but in the best X% stay visible and ticked, rows outside the best X% are dimmed; (6) show a muted note under the Best X% input while the TMDB key is blank and the library has non-anime titles ("Movies and shows use community ratings until a TMDB key is added"); (7) the Ratings card notes scores refresh at each rotation and are cached 30 days, so a first run can show titles unscored.
  - Cleanup pass: grep the page for `MinRating`, `SkipUnrated`, `MinCritic`, `TopRated`, `csFilter`, "rating settings", "filters" and any CSS rule or text left over from the removed filter card; remove or reword every hit so the page mentions only Best X%, the TMDB key and the skip list.
- [ ] **Step 2: Wiring.**
  - Register singletons: `RatingCache`, `AniListCache`, `AniListIdMap` and the TMDB and AniList clients (each `HttpClient` from `IHttpClientFactory`, generic name `"CoverSwapper"`, `User-Agent` `CoverSwapper`, 30 s timeout), `TitleScorer`, `RatingsRefresher`, and `ContentArtworkSource` with the favourites lookup `item => users.GetUsers().Any(u => data.GetUserData(u, item)?.IsFavorite == true)` (as on branch `smart-score`).
  - In `RotateCoversTask.ExecuteAsync`, before rotating, gather `LibraryTitles` for libraries that are enabled, in artwork mode with `BestPercent > 0`, and call `RefreshAsync` inside a `try/catch` that logs and swallows everything except `OperationCanceledException`.
- [ ] **Step 3: Verify.** Run `node --check` on the page's extracted inline script (scratchpad); `dotnet test Jellyfin.Plugin.CoverSwapper.Tests` (all PASS); `dotnet publish Jellyfin.Plugin.CoverSwapper -c Release` (succeeds, no new warnings). State plainly that the page was not exercised in a browser and nothing ran on a real Jellyfin server.
- [ ] **Step 4: Commit** `feat: best-percent settings and score refresh before rotation`.
- [ ] **Step 5: Report** to the owner what changed and what is untested live; ask for a go-ahead before bumping the version and releasing.
