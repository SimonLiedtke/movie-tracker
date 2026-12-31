# Movie Tracker

Personal movie tracker (similar to Letterboxd, without the social features).
API-driven backend in C# with PostgreSQL, multiple frontends (Angular, Vue, Blazor).
There are an Angular, a Vue and a Blazor frontend so far; all of them do the same.

## Screenshots

A look at the app in action (click an image for the full size).

**Sign in**: Users sign in with their Google account.

[![Sign in](docs/screenshots/sign-in.png)](docs/screenshots/sign-in.png)

**My movies**: Everything you logged, put on your watchlist or added manually, searchable and filterable.

[![My movies](docs/screenshots/my-movies.webp)](docs/screenshots/my-movies.webp)

**Diary**: Your viewings by month, filterable by date and tag.

[![Diary](docs/screenshots/diary.png)](docs/screenshots/diary.png)

**Log a viewing**: With rating, review, tags, rewatch and like.

[![Log a viewing](docs/screenshots/log-a-viewing.png)](docs/screenshots/log-a-viewing.png)

**Watchlist**: Movies to watch later, with filters, notes and tags.

[![Watchlist](docs/screenshots/watchlist.png)](docs/screenshots/watchlist.png)

**Activity log**: Everything you did that changed your data.

[![Activity log](docs/screenshots/activity-log.png)](docs/screenshots/activity-log.png)

**Import from Letterboxd**: Brings your diary and watchlist over from a Letterboxd export.

[![Import from Letterboxd](docs/screenshots/import.png)](docs/screenshots/import.png)

## Structure

| Folder      | Content                                                  |
|-------------|----------------------------------------------------------|
| `api/`      | OpenAPI specification -- the contract for all components |
| `backend/`  | ASP.NET Core API, use cases, domain model, EF Core persistence |
| `frontend/` | Frontends: `frontend/angular/` (Angular + Bulma), `frontend/vue/` (Vue + Bulma), `frontend/blazor/` (Blazor WebAssembly + Bulma) |

## Backend layers

```
backend/src/
  MovieTracker.Domain          entities and their rules; depends on nothing
  MovieTracker.Application     use cases (services), the ports they need (repositories, TMDB) and read models
  MovieTracker.Infrastructure  PostgreSQL via EF Core, the TMDB client, the Letterboxd importer; implements the ports
  MovieTracker.Api             HTTP: controllers map requests and results, authentication, the background import worker
```

Dependencies point inwards (Api -> Application -> Domain, Infrastructure -> Application -> Domain). Only the
Infrastructure project accesses the database; controllers call use cases and never see EF Core or the database
context. `ArchitectureTests` in `MovieTracker.Api.Tests` fail if a layer reaches into another.

## Running everything with Docker

The `Dockerfile` in the repository root builds the whole app into one image: the API, which also
serves the built Angular app. `docker-compose.yml` runs it together with PostgreSQL. Only Docker is
required.

```bash
cp .env.example .env    # then fill in the Google and TMDB credentials, see below
docker compose up -d --build
```

The app is then available at http://localhost:8080. For Google sign-in, add
`http://localhost:8080/api/auth/callback/google` as an additional authorized redirect URI of the
OAuth client (see [Signing in with Google](#signing-in-with-google)). The API applies the database
migrations when it starts. The data, including the keys of the session cookies, is kept in the
`postgres-data` volume, so `docker compose down` does not lose it (`docker compose down -v` does).

After changing the code, run `docker compose up -d --build` again.

## Deploying to Render

The app runs on [Render](https://render.com) as one web service built from the `Dockerfile`, next to
a Render PostgreSQL database. `render.yaml` describes the web service.

1. Create the PostgreSQL database in the Render dashboard (if not done yet) and note its region.
2. Create the web service, either:
   - as Blueprint: **New -> Blueprint**, select this repository. Adjust `region` in `render.yaml`
     first if the database is not in Frankfurt. Or
   - by hand: **New -> Web Service**, select this repository, **Language: Docker**, same region as
     the database, and add the environment variables from `render.yaml`.
3. Fill in the secret environment variables:
   - `ConnectionStrings__MovieTracker`: the database's **Internal Database URL**
     (`postgresql://…`, under **Connect -> Internal**).
   - `Authentication__Google__ClientId` and `Authentication__Google__ClientSecret`.
   - `Tmdb__AccessToken` (optional).
4. Add `https://<service name>.onrender.com/api/auth/callback/google` as authorized redirect URI of
   the Google OAuth client.

Every push to the connected branch deploys again; the migrations run when the app starts. The keys
of the session cookies are stored in the database, so users stay signed in across deploys.

The title search ignores accents, which uses the PostgreSQL extension `unaccent`.
A migration creates it. It is one of the standard contrib extensions (included in the
`postgres` Docker image and available on Render) and a trusted one, so the database owner may create it.

## Development

Requirements: .NET 10 SDK, Docker.

```bash
# Start only PostgreSQL
docker compose up -d postgres

# Restore the local dotnet-ef tool
cd backend
dotnet tool restore

# Run the API (applies migrations automatically in Development)
dotnet run --project src/MovieTracker.Api
```

The API listens on http://localhost:5080. The OpenAPI document generated from the code
is available at http://localhost:5080/openapi/v1.json.

## Activity log

The **Activity** page of the frontend (`/activity`, `GET /api/activity-log`) lists what the signed-in user did that
modified the database, most recent first and with the time: logging, changing and deleting viewings (including
rating changes), sharing the diary by link (turning it on, turning it off and replacing the link), putting movies on
the watchlist, changing their notes and tags and removing them, adding, changing, importing
and deleting movies, and Letterboxd imports (one line per import). The use cases write each line in the same save
as the change itself. Saving something unchanged (e.g. the same note again) is not logged. The log keeps the movie's
title, so a line about a deleted movie still reads well. Nothing is logged for actions that happened before the log was added.

## Statistics

The **Statistics** page of the frontend (`/statistics`, `GET /api/statistics`) is what the signed-in user's diary
adds up to. It is about their own viewings only, and a user who logged nothing yet sees zeros rather than an
error.

- **Totals**, over the whole diary: viewings, distinct movies, rewatches, liked, reviews, hours watched, the
  average rating, and the longest and current streak of days with a viewing. A streak counts a day once, however
  much was watched on it, and the current one still counts yesterday, so it does not look broken every morning
  until something is logged.
- **Filters** for everything below the totals: the viewings of this year (the default), of another year or of all
  time, and only those with any or all of several tags, e.g.
  `/statistics?period=2025&tag=cinema&tag=horror&tagMatch=all`, with `period=allTime` for all time. They are in the
  URL, and `GET /api/statistics` takes the same parameters. The totals stay those of the whole diary, and so do the
  tags to choose from (`allTags`). Each of the views below can be collapsed.
- **Viewings per month**, always January to December. Months without a viewing are part of the answer, since a gap
  is part of the picture. For all time, each month is the sum over all years (January is every January in the diary).
- **Viewings per weekday**, always Monday to Sunday, including the days without a viewing. The API numbers them from
  1 (Monday) to 7 (Sunday).
- **How often each rating was given**, over all ten half-star steps, including the ones never given: an empty bar
  is what makes the shape readable.
- **The decades** the watched movies came out in, from the oldest watched decade to the newest. The decades in
  between that nothing was watched from are part of the answer; a decade the user never reached is not.
- **How long the watched movies are**, in the fixed bands under 90, 90 to 120, 120 to 150 and 150 minutes and up.
  The upper end of a band is the lower end of the next, so a film of exactly two hours is a "120 to 150" one.
- **Genres** of the watched movies, and **the tags** of the viewings, each with their own average
  rating. A viewing counts for each genre of its movie, so the genre counts add up to more than the viewings.
  The API returns every tag; the page starts with the ten most used ones and has a button that shows the rest.
- Averages are in half stars, like every rating of the API, and are over the rated viewings only. `runtimeMinutes`
  and `releaseDate` are optional and manually added movies often have neither, so the hours
  come with `viewingsWithKnownRuntime`, and the movies that a breakdown cannot account for are counted in
  `viewingsWithoutRuntime`, `viewingsWithoutGenre` and `viewingsWithoutReleaseDate` instead of being dropped from it. The page
  says what each number is based on rather than presenting a partial sum as the whole truth.
- Each of those counts says how many viewings a part of the statistics leaves out, but not which. The diary
  answers that: `/diary?missing=releaseDate` (also `runtime` and `genre`, see [Diary filters](#diary-filters))
  lists exactly those viewings, and the statistics page links to them (with its own filters), so a gap can be found and filled instead
  of only counted.
- The counting happens in `StatisticsService` from one row per viewing, not in SQL. A personal diary is small
  enough that one testable place for the arithmetic is the better trade; if that ever stops being true, the
  counting moves behind the same `IStatisticsRepository`.
- The frontends draw the bars with CSS, so there is no charting library in any of the three.

## Diary filters

The diary page (`/diary`, `GET /api/diary-entries`) narrows the list by several things at once; every filter is in
the URL, so a filtered diary can be bookmarked and shared.

- **When**: `?from=` and `?to=`, both inclusive. The API answers 400 if `from` is after `to`.
- **Which movie**: `?movieId=`, which is what the movie page links to.
- **Tags**: `?tag=` (repeatable) with `?tagMatch=any` (the default) or `all`, see [Tags](#tags).
- **No tags yet**: `?untagged=true`, the viewings that still have to be tagged. An entry cannot have a tag and no
  tags, so together with `?tag=` it matches nothing; the page turns one off when the other is picked.
- **Rating**: `?ratingFrom=` and `?ratingTo=` in half stars, both inclusive. Unrated viewings are left out as soon
  as either is set, since they cannot be in a range.
- **What the movie does not say**: `?missing=releaseDate`, `?missing=runtime` or `?missing=genre`. These are the
  viewings a part of the [statistics](#statistics) has to leave out, so this turns "1 viewing of a movie that does
  not say when it came out" into which viewing that is. Manually added movies are the usual reason, and the movie
  can be edited from the entry.

The filters combine, so `?missing=runtime&tag=cinema` is both. An unknown value for `missing` or `tagMatch` is a
400 rather than being ignored, so a typo in a hand-written URL does not quietly return everything.

## My movies filters

The my movies page (`/movies`, `GET /api/movies`) filters by title, genre, watched or not, release year, rating and tags,
also all in the URL and combined.

- **Watched**: `?watched=true`, the movies that are in the diary, or `?watched=false`, those that are not. Without it,
  both.
- **Release year**: `?yearFrom=` and `?yearTo=`, both inclusive; the same year in both is just that year. Movies
  without a release date are left out as soon as either is set.
- **Rating**: `?ratingFrom=` and `?ratingTo=` in half stars, both inclusive, like in the [diary](#diary-filters). What
  counts is the latest rating, the one the page shows for the movie. Unrated movies are left out as soon as either is
  set.
- **Tags**: `?tag=` (repeatable) with `?tagMatch=any` (the default) or `all`, see [Tags](#tags). A movie has the tags of
  all of its diary entries and of its watchlist item together, so with `all` one tag can come from the diary and another
  from the watchlist. The page shows them on each movie, with those of the filter highlighted.

## Watchlist filters

The watchlist page (`/watchlist`, `GET /api/watchlist`) filters by title, tags, genres, runtime, release date and the
date added, also all in the URL and combined.

- **Already seen**: `?watched=true`, the movies that are in the diary already, for when a rewatch is what you are in
  the mood for. Logging a movie takes it off the watchlist, so these are the movies that were put on it again
  afterwards.

## Tags

Diary entries and watchlist items can be tagged with free text, e.g. `cinema`, `date night` or `recommended by Alice`.
In the frontends, the tags are a comma-separated field of the diary form and of the watchlist's note editor
("Edit note and tags"). A tag is shown as a small label next to its entry; clicking it lists everything with this tag
(`?tag=…` on the diary and the watchlist). The tag filter of both pages shows every tag of the diary or of the
watchlist (`GET /api/diary-entries/tags`, `GET /api/watchlist/tags`), that of my movies shows both; several can be
selected. A switch lists everything with any of them (the default, `?tag=…&tag=…`) or only what has all of them
(`&tagMatch=all`).
While typing in one of these tags fields, the existing tags of the diary and the watchlist are suggested, so that
the same tag is not added again under a slightly different name.

- Tags are stored trimmed, in lower case, without duplicates and in alphabetical order: `Sci-Fi ` and `sci-fi` are the
  same tag. An entry has at most 20 different tags of at most 50 characters each, without commas.
- Putting a movie on the watchlist again, or editing a diary entry, replaces its tags, like its other fields.
- Logging a movie that is on the watchlist moves it to the diary, and its watchlist tags move along: the new entry gets
  them in addition to the tags that were entered when logging. Nothing gets lost, so a tag of the watchlist cannot be
  left off the entry.
- The API has `tag` as repeatable query parameter of `GET /api/diary-entries`, `GET /api/watchlist` and `GET /api/movies`;
  the diary entries and the watchlist items have a `tags` array, see `api/openapi.yaml`. Tag changes are in the activity
  log. The tags are a `text[]` column of `diary_entries` and `watchlist_items`.
- The Letterboxd import does not read Letterboxd's tags.

## Sharing a diary

A user can share their whole diary by link. Whoever opens the link reads that diary without signing in,
and nothing else of the owner: not their watchlist, their movies or their activity log, and nothing can be
changed through it.

- The link is `<origin>/shared/diary/<token>`. Its token is the only thing that protects the diary, so it is
  160 bits from the cryptographic random number generator, written in
  [Crockford's base32](https://www.crockford.com/base32.html) alphabet: 32 characters of the digits and the
  letters without `I`, `L`, `O` and `U`. It carries neither the owner's identity nor the time it was made.
  Case does not matter, hyphens may group it, and `I`, `L` and `O` are read as `1`, `1` and `0`, so a link
  survives being read aloud, written down or typed again.
- A share does not expire. It is on or off, and turning it off keeps the token, so turning it on again hands out
  the same link -- a link already sent to someone keeps working after a pause. A link that reached someone it
  should not have is retired with **New link**, which puts a new token in its place and makes every link handed
  out so far stop working.
- While a share is off, its link answers exactly like a token that never existed, so nobody can tell from the
  outside whether a diary was ever shared.
- A shared diary is the whole diary, newest viewing first, with the rating, the review, the tags and the rewatch
  and liked marks of each entry -- the same data as `GET /api/diary-entries`. It shows the owner's display name,
  never their email address.
- Posters of manually added movies are served from this app and are otherwise readable by their owner only, so a
  shared entry points at `/api/shared-diaries/{token}/movies/{movieId}/poster` instead. That URL only serves
  movies the shared diary has an entry about: the token opens the diary, not the owner's whole collection.
- Every change to a share is a line of the owner's [activity log](#activity-log): turning the sharing on, turning it
  off and replacing the link. So the owner can see afterwards since when their diary has been readable by link, and
  that a link they no longer trust was really replaced. Reading a shared diary is not logged: the log says what its
  owner did, and a visitor is not told apart from the next one anyway.
- In the frontends, **Share** on the diary page opens `/diary/share`, which creates the link, copies it, turns
  sharing off and on again, and replaces the link with **New link**. A visitor opens `/shared/diary/<token>`,
  which besides the sign-in page is the only page that needs no session; it shows the viewings with their
  posters and has nothing to click into the owner's account.
- The API is `GET`/`PUT /api/diary-share` and `POST /api/diary-share/token` for the owner, and
  `GET /api/shared-diaries/{token}` for a visitor, see `api/openapi.yaml`. The share is one row of
  `diary_shares` and is deleted with its user.

## Signing in with Google

Users sign in with their Google account. Every user has their own diary, watchlist and manually
added movies; movies from TMDB are shared. Sign-in runs on the backend (OAuth "backend for frontend"): the API handles the
Google redirect and keeps the session in an HttpOnly cookie, so the frontend never handles tokens.

One-time setup for local development:

1. In the [Google Cloud console](https://console.cloud.google.com/apis/credentials), configure the
   OAuth consent screen (while it is in "Testing" mode, add your Google account as a test user).
2. Create an OAuth client ID of type **Web application** with the authorized redirect URI
   `http://localhost:4200/api/auth/callback/google` (the Angular, the Vue and the Blazor dev server all use port 4200
   and forward `/api` to the backend).
3. Store the credentials as user secrets (they stay out of the repository):

   ```bash
   cd backend
   dotnet user-secrets set "Authentication:Google:ClientId" "<client id>" --project src/MovieTracker.Api
   dotnet user-secrets set "Authentication:Google:ClientSecret" "<client secret>" --project src/MovieTracker.Api
   ```

Without these settings the API still starts, but signing in answers with 503.

## Movie search with TMDB

Movies are found through [TMDB](https://www.themoviedb.org/) (The Movie Database). Picking a search
result saves the movie in the database, shared by all users and read-only. Movies that TMDB does not
know can be added manually; those are private to the user who added them and can be edited.

The backend calls TMDB, so the access token never reaches the browser. One-time setup:

1. Create a free account on TMDB and request an API key under
   [Settings -> API](https://www.themoviedb.org/settings/api).
2. Store the **API Read Access Token** (the long one, not the API key) as a user secret:

   ```bash
   cd backend
   dotnet user-secrets set "Tmdb:AccessToken" "<read access token>" --project src/MovieTracker.Api
   ```

Optionally, `Tmdb:Language` sets the language of titles and overviews (default `en-US`, e.g. `de-DE`).

Without a token the app still works: the search then only finds your manually added movies.
TMDB's [terms](https://www.themoviedb.org/api-terms-of-use) require the attribution shown in the
footer of the frontend.

## Posters of manual movies

A manually added movie can have a poster from an image file (JPEG, PNG or WebP, at most 5 MB) or from a URL. The
movie form has a file field next to the URL field; when adding a movie, the image is uploaded right after the movie is
saved, and when editing one, a new image replaces the old poster. An image that is chosen wins over the URL.

- The image is stored in PostgreSQL (table `movie_posters`), not on disk, so it survives redeploys on hosts without a
  persistent disk like Render's free plan. It is kept apart from the movie, so listing movies never loads image data,
  and is deleted with the movie.
- The format is detected from the file's content, not from its name or the type the browser sends. SVG is refused
  on purpose: it can contain scripts, and the image is served from the app's own origin.
- The API serves the image at `GET /api/movies/{movieId}/poster` for its owner only (with an `ETag`, so browsers
  revalidate it cheaply), and the movie's `posterUrl` is then this path instead of an external URL. Upload with
  `PUT /api/movies/{movieId}/poster` (`multipart/form-data`, field `file`).
- Saving a movie with `PUT /api/movies/{movieId}` keeps the uploaded poster only if the request carries the movie's
  own `posterUrl` back (what the frontends do when the poster is not touched). Any other `posterUrl`, or none, replaces
  and deletes the image.
- Movies from TMDB keep their TMDB poster; their posters cannot be changed.

## Importing from Letterboxd

The **Import** page of the frontend (`/import`) brings the diary and watchlist over from
[Letterboxd](https://letterboxd.com/). On Letterboxd, open **Settings -> Data -> Export your data**, then
upload the ZIP archive as it is, without unpacking it.

- What is imported: the viewings of `diary.csv` (date, rating, rewatch), their reviews (`reviews.csv`), likes
  (`likes/films.csv`; Letterboxd likes films, so all viewings of a liked film are liked here) and `watchlist.csv`
  (with the date the film was added). Nothing else in the archive, e.g. the profile, is read, and the upload
  is not stored.
- The export contains no TMDB IDs, so each film is mapped to a movie by title and release year (one year off
  is accepted): first to a movie you can use already, then to the match on TMDB, which is
  saved like any movie from the movie search. A film that TMDB does not know becomes a manual movie (private to you,
  dated to the first day of its year). Without a TMDB access token, all films become manual movies. If TMDB fails
  for a film, it is left out and reported, and not turned into a manual movie.
- It takes a while for a big diary (a few TMDB requests per film), so the import runs in the background and
  the page shows its progress. Imports are kept in memory only; after a server restart, upload the file again.
- Importing the same export again is safe: viewings (same movie, same day) and watchlist items that exist
  are skipped, and movies that are known are not looked up on TMDB again. This is also how you retry the
  films that were left out, or import a newer export.
- The API is `POST /api/imports/letterboxd` (multipart upload, answers 202) and
  `GET /api/imports/letterboxd/{importId}`, see `api/openapi.yaml`.

## Running the tests

```bash
cd backend
dotnet test
```

- `tests/MovieTracker.Domain.Tests`: unit tests of the domain model.
- `tests/MovieTracker.Application.Tests`: unit tests of the use cases and the Letterboxd export parsing, against in-memory
  fakes of the ports they need. They run in seconds and need no Docker.
- `tests/MovieTracker.Api.Tests`: integration tests of all endpoints. They start the API in memory against a
  throwaway PostgreSQL container ([Testcontainers](https://dotnet.testcontainers.org/)), so Docker must be running.
  The local development database is not touched.
- `tests/MovieTracker.TestSupport`: helpers shared by the test projects (a plain library, no tests).

### Test coverage

```bash
cd backend
dotnet test --coverage --coverage-output-format cobertura --results-directory coverage/raw
dotnet tool restore
dotnet reportgenerator "-reports:coverage/raw/**/*.cobertura.xml" "-targetdir:coverage/report" \
  "-reporttypes:Html" "-assemblyfilters:+MovieTracker.*;-MovieTracker.*.Tests;-MovieTracker.TestSupport" \
  "-classfilters:-MovieTracker.Infrastructure.Persistence.Migrations.*;-Microsoft.AspNetCore.OpenApi.Generated"
```

Open `backend/coverage/report/index.html`. GitHub Actions does the same on every push: the coverage summary is on the
workflow run's summary page, and the full HTML report is attached to it as the `backend-coverage` artifact.

On pull requests, a comment shows whether the line and branch coverage (in total and per assembly) went up, went down
or stayed the same compared with the latest run on `main` (kept in the Actions cache). The comment is only
informational: it never fails the build, however low the coverage is. Pull requests from forks and from Dependabot cannot
write comments, so they get the comparison on the run's summary page only. The comparison is done by
`.github/scripts/coverage_comment.py`.

## Adding a migration

```bash
cd backend
dotnet ef migrations add <Name> \
  --project src/MovieTracker.Infrastructure \
  --startup-project src/MovieTracker.Api \
  --output-dir Persistence/Migrations
```

## Angular frontend

```bash
cd frontend/angular
npm install
npm start   # http://localhost:4200, proxies /api to the backend
```

## Vue frontend

```bash
cd frontend/vue
npm install
npm start   # http://localhost:4200, proxies /api to the backend
npm test
```

It has the same features and pages as the Angular frontend; see [frontend/vue/README.md](frontend/vue/README.md).
Run only one of the dev servers at a time: they all use port 4200, which the Google OAuth client allows.

The Docker image (see `Dockerfile`) still serves the Angular app. To serve the Vue app instead, build
`frontend/vue` in the Dockerfile's `frontend` stage (`npm ci && npm run build`) and copy its `dist` folder
to `wwwroot`.

## Blazor frontend

```bash
cd frontend/blazor
dotnet run --project src/MovieTracker.Blazor.DevServer   # http://localhost:4200, proxies /api to the backend
dotnet test
```

It has the same features and pages as the Angular and the Vue frontend; see [frontend/blazor/README.md](frontend/blazor/README.md),
which also says how to serve it from the Docker image instead of the Angular app.
Run only one of the three dev servers at a time: all use port 4200, which the Google OAuth client allows.
