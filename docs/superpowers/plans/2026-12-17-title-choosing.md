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

- A library with fewer than 4 titles at 25% still yields at least one title (Task 3).
- All titles unscored while Best X% is on yields no candidates and the rotator leaves the current cover untouched (Task 9).
- A TMDB or AniList outage, bad key or missing id map during refresh logs and continues; rotation still runs (Task 7).
- Saved settings from v0.3.6.0 (with `MinRating`, `TopRatedCount`, etc.) load without error and the old fields vanish (Task 1).
- Random mode never repeats the same title back to back, and a corrupt, missing or undersized image never takes a ranking slot or crashes candidates (Tasks 8, 9).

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

### Task 2: Title score maths

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Scoring/TitleScore.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/TitleScoreTests.cs`

**Interfaces:**
- Produces: `record TmdbRating(double Average, int Votes, DateTime Fetched)` (same shape as on branch `smart-score`); `static class TitleScore` with consts `TmdbPriorMean = 6.5`, `TmdbPriorVotes = 500`, `FavouriteBonus = 1.0`, and `static double? Compute(double? aniList, TmdbRating? tmdb, float? community, bool favourite)`. `aniList` is already on a 0-10 scale (caller divides `averageScore` by 10).

- [ ] **Step 1: Write failing tests** (xUnit `[Fact]`s, assert with `Assert.Equal(expected, actual, 3)`):
  - `AniList_IsUsedAsIs_AheadOfTmdbAndCommunity`: `Compute(8.4, T(7,100000), 5f, false) == 8.4`.
  - `Tmdb_FewVotesPullTowardPrior`: `Compute(null, T(9.2, 12), null, false)` is in 6.5-6.8; `T(8.6, 500_000)` is in 8.59-8.6.
  - `Tmdb_WithZeroVotes_FallsToCommunity`: `Compute(null, T(0,0), 7.4f, false) == 7.4`.
  - `Community_Used_WhenNothingElse`; `Nothing_IsNull`.
  - `Favourite_AddsOne_CapsAtTen_RescuesUnscored`: 7.4 community + fav = 8.4; 9.8 + fav = 10; nothing + fav = 7.5.
- [ ] **Step 2: Run** `--filter TitleScoreTests`. Expected: compile FAIL.
- [ ] **Step 3: Implement `TitleScore.Compute`** per the Global Constraints order. Bayesian average: `(votes*avg + 500*6.5) / (votes + 500)`.
- [ ] **Step 4: Run** `--filter TitleScoreTests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: title score maths`.

---

### Task 3: Best X% ranking

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Scoring/BestOf.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/BestOfTests.cs`

**Interfaces:**
- Produces: `static class BestOf` with `static IReadOnlyList<T> Select<T>(IEnumerable<T> titles, int percent, Func<T, Guid> id, Func<T, double?> score, ISet<Guid> excluded)`. Callers pass only titles that already have a usable image. Returns the kept titles best-first.

- [ ] **Step 1: Write failing tests** with a local `record Item(Guid Id, double? Score)`:
  - `Percent25Of8_Keeps2` (ceil(8*25/100) = 2, the two highest).
  - `FewTitles_StillKeepsOne`: 3 titles at 25% keeps 1; 1 title keeps 1.
  - `Excluded_AreRemovedBeforeRanking`: the top title is excluded; 4 remaining titles at 25% keep 1, and it is the old second-best.
  - `Unscored_DroppedWhenOn_KeptWhenOff`: `percent 25` drops nulls; `percent 0` returns every non-excluded title including unscored.
  - `Percent100_KeepsAllScored`; `Empty_ReturnsEmpty`.
  - `EqualScores_BreakTiesByIdSoResultIsStable`.
- [ ] **Step 2: Run** `--filter BestOfTests`. Expected: compile FAIL.
- [ ] **Step 3: Implement `BestOf.Select`:** drop excluded; if `percent <= 0` return them unranked in id order; else drop null scores, order by score desc then id, `Take(max(1, ceil(count*percent/100.0)))`; clamp percent to 100.
- [ ] **Step 4: Run** `--filter BestOfTests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: best-percent ranking`.

---

### Task 4: TMDB client and rating cache

**Files:**
- Create (port from branch `smart-score` with `git show smart-score:<path> > <path>`): `Scoring/TmdbClient.cs`, `Scoring/RatingCache.cs`
- Modify: `Configuration/PluginConfiguration.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/TmdbTests.cs` (adapt the cache and client tests from `SmartScoreTests.cs` on that branch; drop the `SmartScore.Compute` tests)

**Interfaces:**
- Consumes: `TmdbRating` from Task 2 (do not copy it from the branch's `SmartScore.cs`).
- Produces: `TmdbClient(HttpClient)` with `Task<TmdbRating?> FetchAsync(string kind, string tmdbId, string apiKey, CancellationToken ct)` (`kind` is `"movie"` or `"tv"`; null when TMDB returns 404; throws `TmdbAuthException` on 401); `RatingCache(string dataFolder)` with `static string Key(string kind, string tmdbId)`, `TmdbRating? Get(string key)`, `bool IsFresh(string key, DateTime now)`, `void Set(string key, TmdbRating r)`, `void Save()`, `static readonly TimeSpan MaxAge = 30 days`; `PluginConfiguration.TmdbApiKey` (`string?`).

- [ ] **Step 1:** Port the two files and write the tests (fake `HttpMessageHandler` for 200, 404, 401 with a v3 key in the query and an `eyJ…` token in the Bearer header; cache round-trip through `Save` and a new instance; `IsFresh` false after 31 days; corrupt cache file loads as empty).
- [ ] **Step 2:** Add `TmdbApiKey` to `PluginConfiguration`.
- [ ] **Step 3: Run** `--filter TmdbTests`. Expected: PASS.
- [ ] **Step 4: Commit** `feat: TMDB client and rating cache`.

---

### Task 5: AniDB to AniList id map

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Scoring/AniListIdMap.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/AniListIdMapTests.cs`

**Interfaces:**
- Produces: `AniListIdMap(string dataFolder, HttpClient http)` with `int? Resolve(int? anidbId, int? malId)` (AniDB first, then MAL; null when unmapped or map not loaded), `bool IsStale(DateTime now)` (missing file or older than 30 days), `Task RefreshAsync(CancellationToken ct)` (download, keep only entries with an `anilist_id`, save `anilist-map.json` atomically via temp file + move; on failure keep the old file and rethrow `HttpRequestException`).

- [ ] **Step 1: Write failing tests** using a fake handler serving a small JSON array (`[{"anidb_id":1,"anilist_id":10,"mal_id":100},{"anidb_id":2,"mal_id":200},{"mal_id":300,"anilist_id":30}]`): `Resolve(1,null)==10`; `Resolve(2,null)==null` (no AniList id); `Resolve(null,300)==30`; `Resolve(999,null)==null`; `Resolve` prefers the AniDB match over MAL; `IsStale` true before refresh, false after, true when the file is 31 days old (set `File.SetLastWriteTimeUtc`); a failed refresh keeps a previously saved map; a new instance reads the saved file.
- [ ] **Step 2: Run** `--filter AniListIdMapTests`. Expected: compile FAIL.
- [ ] **Step 3: Implement.** Parse with `JsonDocument` streaming (the file is about 7.5 MB); store `Dictionary<int,int>` for AniDB and for MAL; persist the trimmed pairs.
- [ ] **Step 4: Run** `--filter AniListIdMapTests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: AniDB to AniList id map`.

---

### Task 6: AniList client and cache

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Scoring/AniListClient.cs`, `Jellyfin.Plugin.CoverSwapper/Scoring/AniListCache.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/AniListTests.cs`

**Interfaces:**
- Produces: `record AniListEntry(double? Score, DateTime Fetched)` (`Score` already 0-10, null when AniList has no score); `AniListClient(HttpClient)` with `Task<IReadOnlyDictionary<int, AniListEntry>> FetchAsync(IReadOnlyList<int> aniListIds, CancellationToken ct)` (POST GraphQL `Page(perPage: 50) { media(id_in: $ids, type: ANIME) { id averageScore idMal } }`, at most 50 ids per call, ids AniList does not return are simply absent; throws `HttpRequestException` on non-success); `AniListCache(string dataFolder)` with `AniListEntry? Get(int id)`, `bool IsFresh(int id, DateTime now)`, `void Set(int id, AniListEntry e)`, `void Save()` (file `anilist-scores.json`, 30-day freshness, same pattern as `RatingCache`).

- [ ] **Step 1: Write failing tests** with a fake handler: the request body contains `id_in` and the ids; `averageScore: 84` becomes `8.4`; `averageScore: null` becomes a null score entry; a 120-id call is split into three requests (50, 50, 20); a 500 response throws `HttpRequestException`; cache round-trip and 31-day staleness; corrupt file loads empty.
- [ ] **Step 2: Run** `--filter AniListTests`. Expected: compile FAIL.
- [ ] **Step 3: Implement** both classes.
- [ ] **Step 4: Run** `--filter AniListTests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: AniList client and score cache`.

---

### Task 7: Ratings refresher

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Scoring/TitleInfo.cs`, `Jellyfin.Plugin.CoverSwapper/Scoring/RatingsRefresher.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/RatingsRefresherTests.cs`

**Interfaces:**
- Produces: `record TitleInfo(Guid Id, string Name, TitleKind Kind, int? AniListId, int? AniDbId, int? MalId, string? TmdbId, float? CommunityRating, bool IsFavourite, IReadOnlyDictionary<ImageType, IReadOnlyList<string>> Images)` and `enum TitleKind { Movie, Series, Other }` (`ImageType` is `MediaBrowser.Model.Entities.ImageType`). Static helper `int? TitleInfo.ResolveAniListId(AniListIdMap map)` returning `AniListId ?? map.Resolve(AniDbId, MalId)`; `string? TmdbKey` property returning `RatingCache.Key("movie"|"tv", TmdbId)` for Movie/Series with a TMDB id, else null.
- `RatingsRefresher(RatingCache tmdb, TmdbClient tmdbClient, AniListCache aniList, AniListClient aniListClient, AniListIdMap map, ILogger<RatingsRefresher> logger)` with `Task RefreshAsync(IReadOnlyList<TitleInfo> titles, string? tmdbApiKey, CancellationToken ct)`. Const `MaxLookupsPerRun = 400`. Never throws except `OperationCanceledException`.

- [ ] **Step 1: Write failing tests** with fake handlers and a temp folder:
  - Stale TMDB entry is fetched and cached; fresh entry is not fetched again.
  - Blank TMDB key skips TMDB entirely (no HTTP call).
  - `TmdbAuthException` stops TMDB lookups, logs once, and AniList still runs.
  - TMDB `HttpRequestException` on one title does not stop the others and leaves it uncached (retry next run).
  - A TMDB 404 is cached as `TmdbRating(0,0,now)` so it is not re-asked for 30 days.
  - Anime with only an AniDB id: the map is refreshed when stale (only because such a title exists), the resolved AniList id is fetched in one batch, the score is cached.
  - No AniDB ids among the titles: the map is never downloaded.
  - AniList outage (`HttpRequestException`) and map download failure each log and leave existing cache intact; the call completes normally.
  - More than 400 stale titles: only 400 TMDB lookups and at most 400 AniList ids are requested in one run.
- [ ] **Step 2: Run** `--filter RatingsRefresherTests`. Expected: compile FAIL.
- [ ] **Step 3: Implement** `TitleInfo` and `RatingsRefresher`, based on `Scoring/RatingsRefresher.cs` from branch `smart-score` (250 ms delay between TMDB calls; skip the delay when the call was not made). Each stage (map, AniList, TMDB) is wrapped so one failing never skips the next.
- [ ] **Step 4: Run** `--filter RatingsRefresherTests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: refresh TMDB and AniList scores`.

---

### Task 8: Image usability

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Images/ImageUsability.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/ImageUsabilityTests.cs`

**Interfaces:**
- Produces: `static class ImageUsability` with `static bool IsUsable(string path, ImageType type)` (false for a missing file, unreadable header, or too small; never throws) and `static (int Width, int Height)? ReadSize(string path)` using `SKCodec.Create(path)?.Info`.

- [ ] **Step 1: Write failing tests** generating PNGs with SkiaSharp into a temp dir: 1920x1080 backdrop usable; 1279x720 backdrop not; 1280x1280 backdrop not (not wider than tall); 1280x720 thumb usable; 600x900 poster usable; 599x900 poster not; 600x200 banner usable; missing file false; a text file named `x.jpg` false.
- [ ] **Step 2: Run** `--filter ImageUsabilityTests`. Expected: compile FAIL.
- [ ] **Step 3: Implement** with the floors from Global Constraints; `ImageType.Primary` and `Banner` use the poster/banner rule (width at least 600), `Backdrop` and `Thumb` the wide rule; any other type is false.
- [ ] **Step 4: Run** `--filter ImageUsabilityTests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: image size floors read from the header`.

---

### Task 9: Title-first candidates and the title list

**Files:**
- Create: `Jellyfin.Plugin.CoverSwapper/Scoring/TitleScorer.cs`
- Modify: `Jellyfin.Plugin.CoverSwapper/Sources/ContentArtworkSource.cs`
- Modify: `Jellyfin.Plugin.CoverSwapper/Api/TitlesController.cs`
- Test: `Jellyfin.Plugin.CoverSwapper.Tests/TitleScorerTests.cs`, `Jellyfin.Plugin.CoverSwapper.Tests/CandidateTests.cs`; delete `TitleFilterTests.cs` and the `Spread` tests if any exist (the 200-image cap goes).

**Interfaces:**
- Consumes: `TitleScore.Compute`, `BestOf.Select`, `TitleInfo`, `RatingCache`, `AniListCache`, `AniListIdMap`, `ImageUsability.IsUsable`.
- Produces:
  - `TitleScorer(RatingCache tmdb, AniListCache aniList, AniListIdMap map)` with `double? Score(TitleInfo t)` (looks up cached values only, never HTTP).
  - `static class CandidateBuilder` with `static IReadOnlyList<string> Build(IReadOnlyList<TitleInfo> titles, LibrarySetting library, Func<TitleInfo, double?> score, Func<string, ImageType, bool> usable, Random rng)` and `static IReadOnlyList<(TitleInfo Title, double? Score, bool InBest)> Overview(IReadOnlyList<TitleInfo> titles, LibrarySetting library, Func<TitleInfo, double?> score, Func<string, ImageType, bool> usable)`.
  - `ContentArtworkSource` ctor `(ILibraryManager, Func<PluginConfiguration>, TitleScorer scorer, Func<BaseItem, bool> isFavourite)`; `IReadOnlyList<TitleInfo> LibraryTitles(Guid libraryId)` (public, builds `TitleInfo` from `BaseItem`: provider ids `AniList`, `AniDB`, `MyAnimeList` read via `GetProviderId`, TMDB via `MetadataProvider.Tmdb`, images via `GetImages(type)` limited to existing files); `GetCandidates(LibrarySetting)` and `GetTitles(Guid)` returning `(Guid Id, string Name, double? Score, bool InBest)` for every title in the library by name (skip-listed titles included, `InBest` false for them).
  - `GET CoverSwapper/Titles/{libraryId}` returns `{ id, name, score, inBest }`.

- [ ] **Step 1: Write failing `TitleScorerTests`:** anime with AniList id and cached score 8.4 scores 8.4; anime with only an AniDB id uses the map; anime whose AniList score is null falls to TMDB then community; movie with cached TMDB rating is Bayesian; series with no data uses community; favourite adds 1.
- [ ] **Step 2: Write failing `CandidateTests`** (fake `usable`, a fixed `Random`):
  - One path per title: a title with ten usable backdrops contributes exactly one candidate; across 2000 calls over two titles (ten images vs one) each title is chosen as candidate-by-position equally (the list always has the same two titles in title-id order).
  - Result order is by title id.
  - At 25% over 8 titles only the 2 best appear; BestPercent 0 returns all non-skipped titles including unscored.
  - A skip-listed top title does not take a slot.
  - A title whose only images fail `usable` is not ranked and not returned, and does not displace a lower title from the top slice.
  - All titles unscored with BestPercent 25 returns an empty list.
  - Title owning `library.LastImagePath` is represented by that exact path (so random mode never repeats it); with a single title it stays put.
  - `Overview` marks `InBest` for the kept titles only and lists excluded titles with `InBest == false`.
- [ ] **Step 3: Run** `--filter "TitleScorerTests|CandidateTests"`. Expected: compile FAIL.
- [ ] **Step 4: Implement** `TitleScorer`, `CandidateBuilder`, the `ContentArtworkSource` changes and the controller response. Candidate pipeline: titles with at least one usable image of the library's chosen types (`TypesFor`), scored, `BestOf.Select(…, library.BestPercent, …, excluded set)`, ordered by title id, one random usable image each (the `LastImagePath` rule above). `ImagePicker` is unchanged. If `TypesFor` is empty return no candidates.
- [ ] **Step 5: Run** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests`. Expected: PASS (including the existing `RotateCoversTaskTests`, whose fake source already proves an empty candidate list leaves the cover alone; add one assertion there if it does not).
- [ ] **Step 6: Commit** `feat: pick covers title-first from the best X% of titles`.

---

### Task 10: Settings page

**Files:**
- Modify: `Jellyfin.Plugin.CoverSwapper/Configuration/configPage.html`

**Interfaces:**
- Consumes: `GET CoverSwapper/Titles/{libraryId}` rows `{ id, name, score, inBest }`; `LibrarySetting.BestPercent`; `PluginConfiguration.TmdbApiKey`.

- [ ] **Step 1:** Add a "Ratings" card (where the removed filter card was): password-style input `#csTmdbKey` (label "TMDB API key (optional)"), text "Anime are scored from AniList and need no key. Movies and shows use TMDB when a key is given, otherwise Jellyfin's community rating." Load `TmdbApiKey` into it and save it as `cfg.TmdbApiKey` (blank saves as null).
- [ ] **Step 2:** In each library card (artwork mode only, near "Images to use"): number input `.csBest` (1-100, label "Use the best this % of titles (0 = all)") with the short explanation "Each library draws covers only from its top-scored titles. Titles without a score are left out while this is on." Load from `s.BestPercent` (default 25 when the setting is absent); save `BestPercent` clamped to 0-100 (blank = 25).
- [ ] **Step 3:** In the skip list rows show the score (`t.score == null ? 'unscored' : t.score.toFixed(1)`) and a "best X%" marker when `t.inBest`; change the empty-state and helper text to say the list reflects saved settings (save, then reopen).
- [ ] **Step 4: Verify.** Extract the inline script to the scratchpad and run `node --check`; build with `dotnet build` (the page is an embedded resource). Expected: no errors. State plainly in the report that the page was not exercised in a browser.
- [ ] **Step 5: Commit** `feat: best-percent and ratings settings`.

---

### Task 11: Wire it up and verify

**Files:**
- Modify: `Jellyfin.Plugin.CoverSwapper/PluginServiceRegistrator.cs`
- Modify: `Jellyfin.Plugin.CoverSwapper/Tasks/RotateCoversTask.cs`
- Modify: `Jellyfin.Plugin.CoverSwapper.Tests/RotateCoversTaskTests.cs` (only if the constructor change requires it)

**Interfaces:**
- Consumes: everything above. `RotateCoversTask(CoverRotator, ImageStore, RatingsRefresher, ContentArtworkSource, ILogger<RotateCoversTask>)`.

- [ ] **Step 1: Register** singletons: `RatingCache`, `AniListCache`, `AniListIdMap` and the TMDB/AniList clients (each `HttpClient` from `IHttpClientFactory` with a generic name such as `"CoverSwapper"`, a generic `User-Agent` of `CoverSwapper`, 30 s timeout), `TitleScorer`, `RatingsRefresher`, and `ContentArtworkSource` with the favourites lookup `item => users.GetUsers().Any(u => data.GetUserData(u, item)?.IsFavorite == true)` (as on branch `smart-score`).
- [ ] **Step 2: In `RotateCoversTask.ExecuteAsync`,** before rotating, gather `LibraryTitles` for libraries that are enabled, in artwork mode and have `BestPercent > 0`, then call `RefreshAsync` inside a `try/catch` that logs and swallows everything except `OperationCanceledException`.
- [ ] **Step 3: Verify.** `dotnet test Jellyfin.Plugin.CoverSwapper.Tests` Expected: all PASS. `dotnet publish Jellyfin.Plugin.CoverSwapper -c Release` Expected: succeeds with no new warnings. `git status` clean apart from intended files.
- [ ] **Step 4: Commit** `feat: refresh scores before each rotation`.
- [ ] **Step 5: Report** to the owner: what changed, that nothing was run on a real Jellyfin server (AniList, TMDB, Fribb map and the page are untested live), and ask for a go-ahead before bumping the version and releasing.
