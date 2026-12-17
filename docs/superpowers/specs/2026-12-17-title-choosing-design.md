# Choosing which titles supply covers (artwork mode)

Status: approved by owner, 2026-12-17.

## Intent
Cover art from the owner's movies, shows and anime varies a lot in quality. Artwork mode should draw only from the best titles, judged by something better than Jellyfin's bare community rating, and it should work for anime (the owner runs Shoko, so anime carry AniDB ids). The owner asked for this redone from scratch rather than adding to the current pile of filters (minimum rating, top N, skip unrated, smart-score toggle).

## Goals
- One quality score per title; each library uses only its best X% of titles.
- Anime scored from AniList's raw score (no popularity weighting, so niche favourites rank on merit); movies and shows from TMDB, weighted by vote volume so a 9.2 from 12 votes does not beat an 8.6 from 500,000.
- Titles are chosen fairly: a title with ten backdrops is no likelier than a title with one.
- Tiny or oddly shaped images are never used.
- The hand-picked skip list stays, and shows each title's score and whether it is in the best X%.

## Non-goals
Music (the owner is probably deleting that library; leave its code alone for now), watch-activity signals, per-title pins or weights, calling the Shoko server, critic ratings (removed: they do not work), carrying over old filter values.

## Clearing first
Start from released v0.3.6.0 (`main`). The unreleased branches `per-library-scoring` and `smart-score` are not merged; reuse only `TmdbClient`, `RatingCache`, the Bayesian `SmartScore` idea (TMDB only) and the favourites lookup. Remove `MinRating`, `SkipUnrated`, `TopRatedCount`, `PassesRatings`, `TopRated`, the global scoring fields and their page controls. Saved old values are ignored (unknown XML is skipped on load). `ExcludedItemIds` stays.

## Approaches considered
- **A. One score, best X% per library, title-first picking (chosen by the owner).**
- B. Soft weighting, no cutoff: better titles appear more often. Rejected: weak titles still appear, which is what the owner wants to avoid.
- C. Keep the current filters and bolt on AniList. Rejected: keeps the pile and the images-not-titles bias.

## Design
**Settings.** `LibrarySetting.BestPercent` (int, default 25, 0 = off, 1-100). Global `PluginConfiguration.TmdbApiKey` (kept). Nothing else; the image size floor is a constant.

**Score (0-10) per title, first match wins.**
1. Anime: the title has an AniList id, else an AniDB id mapped to AniList, else a MyAnimeList id. Score = AniList `averageScore/10` as is, with no vote weighting (the owner likes highly rated niche titles, so popularity must not pull them down). An anime with no AniList score falls to rule 2 or 3.
2. Else a movie or series with a TMDB id: Bayesian average of TMDB `vote_average` and `vote_count`, prior mean 6.5, weight 500.
3. Else Jellyfin's community rating as is.
4. Else unscored.
Then +1.0 (cap 10) if any Jellyfin user favourited the title. Favourites rescue an unscored title (base 6.5).

**AniDB to AniList.** Download `https://raw.githubusercontent.com/Fribb/anime-lists/master/anime-list-full.json` (about 7.5 MB, checked 2026-12-17: 40,072 entries, fields `anidb_id`, `anilist_id`, `mal_id`), keep a trimmed id map on disk, refresh every 30 days, only when a library has an item with an AniDB id. AniList lookups use the GraphQL endpoint `https://graphql.anilist.co`, no key, batched with `id_in` (50 per request), at most 400 titles per run, cached 30 days in the same style as `RatingCache`. A title with no mappable id is not guessed by name; it falls to rule 2 or 3.

**Best X%.** Computed per library over titles that are scored and have at least one usable image (so the top slice never holds titles with no art). Keep the top ceil(count x X/100) titles by score, at least 1. Skip-listed titles are removed before ranking, so they do not take slots. Unscored titles are excluded while X is on; when X is off every non-skipped title is used.

**Usable image.** One of the library's chosen image types, file exists, decodes, and meets the floor: backdrops and thumbs at least 1280 wide and wider than tall; posters and banners at least 600 wide. Size is read from the image header, not a full decode.

**Picking.** `ContentArtworkSource.GetCandidates` returns one path per title, ordered by title id, the image chosen at random from that title's usable images on each call. Sequential and random modes in `ImagePicker` then walk titles, not images. The 200-image path-order cap is removed. `LastImagePath` still decides the "single candidate stays put" rule.

**Page.** Per library card (artwork mode): "Use the best [25] % of titles" with a short explanation, and the existing skip list. The global TMDB key field stays under a short "Ratings" card that also says anime use AniList with no key. Skip-list rows show the score and a "best X%" marker; the list reflects saved settings.

**Refresh step.** Before rotating, the scheduled task fills stale or missing TMDB, AniList and id-map entries for artwork-mode libraries with BestPercent above 0, bounded as above, never failing the rotation.

## Constraints
Jellyfin plugin, net10.0, `Jellyfin.Controller` 12.4.0. Only TMDB ids, AniList ids and the owner's TMDB key leave the server. Release flow needs the owner's go-ahead each time. Work natively, no subagents.

## Left to the builder
Exact AniList GraphQL fields (`averageScore`, `idMal`), caching file layout, image header reading (SKCodec), tests for scoring, ranking, picking fairness, id mapping and the title-first candidate list, and how existing libraries with the old fields load.

## Test notes
Few votes versus many votes, favourite boost, unscored library, library with fewer than 4 titles at 25%, skip-listed title not taking a slot, ten-backdrop title versus one-backdrop title, AniDB id that is absent from the map, AniList or TMDB outage (use cache, never fail rotation), image under the floor.
