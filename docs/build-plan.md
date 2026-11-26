# Study Portal Build Plan (StudiesToday-style)

Nov 26, 2026 · @NullStack Technologies

## Summary

Build one ASP.NET Core 10 monolith that renders every public page on the server and serves it from cache. Keep SQLite as the single source of truth and put every file in Cloudflare R2 behind Cloudflare's CDN. Most StudiesToday pages are read-only, so this plan treats the product as a content site that also has a quiz engine. It is not an app with content bolted on.

Guiding rules for a solo developer:

- **One process, one database, one deploy.** No microservices, queues or Redis until a measured bottleneck asks for them.
- **Content is the product.** Spend most of the effort on the admin panel and bulk-import tools, because you will be adding tens of thousands of items.
- **Public pages need no login.** Treat accounts as an optional later layer for saving progress and test history.
- **SEO is the distribution channel.** Clean URLs, structured data, sitemaps and fast pages matter more than any feature.
- **Target:** an MVP covering CBSE classes 6–12 (notes, worksheets, sample papers, MCQs) in about 10–12 weeks. Add boards, exams and accounts after that.

## What StudiesToday does

StudiesToday is a large taxonomy of boards, classes, subjects and chapters. Each chapter holds several kinds of resources, and most of them are PDFs or HTML text. It has no visible login or search. Its traffic comes almost entirely from search engines landing on deep pages. ([homepage](https://www.studiestoday.com/))

| Area | What it contains | Build priority |
| --- | --- | --- |
| Boards & courses | CBSE 1–12, ICSE 6–10, ISC, about 20 state boards, plus JEE, NEET, CUET, NTSE, Olympiads, CTET, UGC NET | CBSE first, the rest as data |
| Download hub | NCERT solutions, sample papers, past papers, worksheets, assignments, notes, eBooks, HOTS, VBQs, syllabus | MVP |
| Solutions | NCERT plus guide-book solutions (RD Sharma, RS Aggarwal, TS Grewal and others) | MVP for NCERT only (see Risks) |
| MCQs | Questions with answers by class, subject and chapter, plus exam banks | MVP |
| Mock tests | Timed online tests for classes and competitive exams | Phase 2 |
| Worksheets | Printable sets from pre-school to class 12 | MVP |
| Blog, essays, grammar | Long-form SEO articles | Phase 3 |

Its URL scheme is `/{content-type}/{numeric-id}/{slug}.html`, for example `/ncert-solution/10/class-x.html` and `/worksheets/6/class-vi.html`. Pages offer read-online or download-as-PDF. Your version can beat it on three things it lacks: site search, a fast mobile PDF reader, and a modern quiz UX with explanations.

## Architecture

Run a single ASP.NET Core 10 (LTS, supported to November 2028) process behind Caddy, with Cloudflare in front. Cloudflare absorbs most traffic, so the VPS only renders cache misses, the admin panel and quiz submissions. ([.NET 10 announcement](https://devblogs.microsoft.com/dotnet/announcing-dotnet-10/))

&#91;embedded content: system architecture · 1 VPS, Cloudflare edge, R2 storage\]

Files never pass through the app on the way to students. They go straight from R2's public domain through Cloudflare's cache. The app only writes to R2: it issues presigned uploads to the admin panel and runs the Litestream backups.

Solution layout (one repo, one deployable):

- `Site.Web`: Razor Pages for public pages, an `Areas/Admin` area for the admin panel, plus Minimal API endpoints for htmx partials and quiz posts.
- `Site.Core`: entities, services, slug and SEO helpers. No web dependencies.
- `Site.Data`: EF Core `DbContext`, migrations and FTS5 setup. Use Dapper for the hot read queries if EF Core profiling shows they need it.
- `Site.Tests`: xUnit plus `WebApplicationFactory` smoke tests that hit every page type.

Frontend build: use the Tailwind CSS v4 standalone CLI, so Node is not needed in production. Use two CSS entry points: `site.css` (Tailwind only, small) and `admin.css` (Tailwind + DaisyUI). Vendor htmx and Alpine.js as fingerprinted static files rather than loading them from a CDN.

## Data model

Model the site as one taxonomy tree plus resources hung on its nodes. That way a new board, exam or class is data, not code. Everything below is a table in one SQLite file.

| Table | Key columns | Notes |
| --- | --- | --- |
| `Category` | Id, ParentId, Kind (board / exam / class / subject / chapter), Name, Slug, Path, SortOrder, SeoTitle, SeoDescription, IntroHtml | Self-referencing tree. Store a materialised `Path` (`cbse/class-10/science/ch-1-chemical-reactions`) for one-query lookups. |
| `ResourceType` | Id, Name, Slug (`ncert-solutions`, `worksheets`, `sample-papers`, `notes`, `mcq`) | Small lookup table that drives the menus. |
| `Resource` | Id, CategoryId, ResourceTypeId, Title, Slug, BodyHtml, Status (draft / published), PublishedAt, UpdatedAt, Year, ViewCount | One page. It can hold HTML, files, or both. |
| `ResourceFile` | Id, ResourceId, R2Key, FileName, Bytes, Pages, Sha256, ThumbnailKey | One or more PDFs per page. Use the hash for de-duplication. |
| `Question` | Id, CategoryId (chapter), Type (single / multi / true-false / assertion-reason), StemHtml, ExplanationHtml, Difficulty, Source | The MCQ bank, reused by MCQ pages and mock tests. |
| `QuestionOption` | Id, QuestionId, TextHtml, IsCorrect, SortOrder |  |
| `Test` | Id, CategoryId, Title, Slug, DurationMin, MarksCorrect, MarksWrong, ShuffleQuestions | A mock test. |
| `TestQuestion` | TestId, QuestionId, SortOrder | Many-to-many join. |
| `TestAttempt` | Id, TestId, UserId (nullable), AnonToken, StartedAt, SubmittedAt, Score, AnswersJson | Anonymous attempts are allowed. Prune them after 90 days. |
| `Redirect` | FromPath, ToPath, StatusCode | Protects SEO when slugs change. |
| `AdminUser` + ASP.NET Identity tables |  | Admin only at first. Add student accounts in phase 3. |
| `AuditLog` | Id, UserId, Entity, EntityId, Action, At, DiffJson | Who changed what. |

SQLite settings to apply on every connection: `journal_mode=WAL`, `synchronous=NORMAL`, `busy_timeout=5000`, `foreign_keys=ON`. Litestream needs WAL mode, so set it early.

Write contention: send all writes through one scoped `DbContext` per request and keep transactions short. Run bulk imports as one transaction per batch of about 500 rows. A content site has well under 1% writes, so SQLite's single writer is not a constraint here.

Search: create one FTS5 virtual table `SearchIndex(Title, Body, CategoryPath, ItemType UNINDEXED, ItemId UNINDEXED)` with the `unicode61 remove_diacritics 2` tokenizer and `prefix='2 3'` for type-ahead. Keep it in sync with triggers on `Resource` and `Question`. Rank results with `bm25()` and show matches with `snippet()`. ([SQLite FTS5](https://sqlite.org/fts5.html), [EF Core + FTS5 sample](https://www.github.com/VahidN/EFCoreSQLiteFTS))

## URLs and SEO

Use readable, hierarchical, ID-free URLs that never change once published. StudiesToday's numeric IDs and `.html` suffixes are a legacy habit, so don't copy them.

| Page | URL pattern | Example |
| --- | --- | --- |
| Board hub | `/{board}` | `/cbse` |
| Class hub | `/{board}/{class}` | `/cbse/class-10` |
| Subject hub | `/{board}/{class}/{subject}` | `/cbse/class-10/science` |
| Resource-type listing | `/{board}/{class}/{subject}/{type}` | `/cbse/class-10/science/worksheets` |
| Chapter page | `/{board}/{class}/{subject}/{chapter}` | `/cbse/class-10/science/chemical-reactions-and-equations` |
| Resource page | `/{board}/{class}/{subject}/{type}/{slug}` | `/cbse/class-10/science/sample-papers/2026-set-1` |
| MCQ practice | `/mcq/{board}/{class}/{subject}/{chapter}` | `/mcq/cbse/class-10/science/light` |
| Mock test | `/mock-test/{slug}` | `/mock-test/cuet-general-test-1` |

Routing: register one catch-all Razor Page (`/{**path}`) that resolves `Category.Path` or `Resource` from the database, plus explicit routes for `/mcq`, `/mock-test`, `/search` and `/admin`. Check the `Redirect` table before returning a 404. Lower-case every URL, drop trailing slashes, and 301-redirect anything else to the canonical form.

On-page SEO checklist:

- Write a unique `<title>` and meta description per page from templates, for example "NCERT Solutions Class 10 Science Chapter 1 – Free PDF", with an admin override.
- Add a `<link rel=canonical>`, Open Graph tags and `BreadcrumbList` JSON-LD on every page.
- Add `Quiz` / `Question` structured data on MCQ pages and `LearningResource` on resources.
- Render the full content in HTML on the server. htmx may add interactivity, but no indexable text should depend on JavaScript.
- Generate sitemap index files (`/sitemap.xml` pointing to 50k-URL chunks) with `lastmod`, rebuilt nightly by a hosted job. Ping IndexNow (Bing, Yandex) when content is published.
- Make internal links dense: breadcrumbs, sibling chapters, "other resources for this chapter" and "next chapter". This is how StudiesToday ranks.
- Thin pages hurt: every resource page needs at least 150–300 words of original intro text, not just a PDF embed.
- Targets: Core Web Vitals LCP < 2.0 s on 4G, CLS < 0.05, and under 50 KB of JavaScript on public pages.

## Content pipeline and admin panel

The admin panel is where a solo developer wins or loses: StudiesToday-scale means 20,000+ pages. Build bulk tools before polishing single-item forms.

Admin features, in build order:

1. **Taxonomy tree editor.** A drag-to-reorder tree using htmx + SortableJS, with inline rename and slug generation. Lock a slug once its page is published.
2. **Resource editor.** Title, category picker (htmx cascading selects), type, a rich-text body (TipTap or Trix via Alpine), file attachments, SEO fields and a draft/publish toggle.
3. **Direct-to-R2 uploads.** The browser asks the app for a presigned PUT URL (AWSSDK.S3 pointed at the R2 endpoint, 10-minute expiry). It uploads straight to R2, then posts the key back. Large PDFs never touch Kestrel.
4. **Bulk import.** Upload a CSV plus a ZIP of PDFs. A hosted `BackgroundService` validates rows, uploads files, creates resources as drafts and reports progress over htmx polling (`hx-trigger="every 2s"`).
5. **MCQ importer.** Import questions from CSV or a Word/Excel template, with KaTeX-style math (`$...$`) and images. Show a preview before commit.
6. **Post-processing job.** For each PDF: count pages and render a first-page thumbnail to WebP (PDFtoImage / PDFium), computing a SHA-256 for duplicate checks. Optionally stamp a footer watermark with your domain.
7. **Housekeeping.** A redirect manager, audit log, a broken-link report (resources with no file and no body), and a sitemap rebuild button.

R2 conventions:

- Use two buckets. `content-public` is served on a custom domain (`files.yoursite.in`) through Cloudflare's cache. `db-backups` is private.
- Use content-addressed keys, `pdf/{sha256[0..2]}/{sha256}.pdf`, so files are immutable. Serve them with `Cache-Control: public, max-age=31536000, immutable`.
- Set the download filename with `Content-Disposition` at upload (`ncert-class-10-science-ch1.pdf`). Students search for those names.
- R2 has no egress fees, which is the main reason it suits a PDF-heavy site.

Admin security: put it under `/admin`, require cookie auth plus TOTP 2FA, and add a Cloudflare Access or IP-allowlist rule on `/admin*` as a second wall.

## Public features

Each feature below is a server-rendered page, with htmx and Alpine adding behaviour on top. None needs a JavaScript framework.

| Feature | How to build it on your stack |
| --- | --- |
| Hub and chapter pages | Razor partials for a resource-type tab strip. Switch tabs with `hx-get` + `hx-push-url` so every tab is also a real, crawlable URL. |
| PDF reader | Show the first-page thumbnail and page count first. Open the PDF in a lazily loaded PDF.js viewer on click (mobile users on 4G will thank you), with a plain "Download PDF" link to the R2 URL. Don't auto-load PDFs. |
| MCQ practice | Show 10 questions per page. Each option is a form posting via `hx-post` to `/api/mcq/{id}/check`, which returns a partial with right/wrong plus the explanation. Keep the answer key server-side so it is not in the page source. Use `hx-get` "load more" for pagination, with a crawlable `?page=2` fallback. |
| Mock tests | Start the test with `POST /mock-test/{slug}/start`, which creates a `TestAttempt` and returns a signed token. Alpine holds the timer and answers in `localStorage` so a refresh loses nothing. Submit with one POST, score on the server, and show a result page with a per-question review. |
| Search | Make `/search?q=` a normal page. Add a header box with `hx-get="/search/suggest"` and `hx-trigger="input changed delay:250ms"` that returns the top 8 FTS5 hits. |
| Math and science notation | Render KaTeX on the server at save time where possible, otherwise client-side auto-render limited to MCQ pages. |
| Print-friendly worksheets | Add a `@media print` stylesheet and a "Print" button. Teachers are a large audience. |
| Hindi and regional content | Use UTF-8 throughout, add a `lang` attribute per resource, and keep the FTS5 `unicode61` tokenizer (it handles Devanagari word breaks well enough to start). |

Phase 3 features: optional student login (Google sign-in via ASP.NET Identity external login) for saved progress, bookmarks and test history; a teacher worksheet builder; a WhatsApp/Telegram share button on every resource.

## Performance and caching

Use three cache layers so that a typical page view never reaches SQLite.

1. **Cloudflare edge.** Add a Cache Rule "cache everything" for anonymous HTML (bypass when an auth cookie is present or the path starts with `/admin`, `/api` or `/search`). Send `Cache-Control: public, s-maxage=86400, max-age=300`. On publish, call the Cloudflare purge-by-URL API for the changed page and its parent hubs.
2. **ASP.NET Core Output Caching.** Use the built-in `AddOutputCache` with tag-based eviction (`tag: category:{id}`) to cover cache misses and Cloudflare's per-PoP cold caches.
3. **In-memory data cache.** Keep the whole taxonomy tree (a few thousand nodes) in `IMemoryCache`. Rebuild it on any category change. Menus and breadcrumbs then cost nothing.

Other practices:

- Add indexes on `Category.Path`, `(Resource.CategoryId, ResourceTypeId, Status)`, `Resource.Slug` and `Question.CategoryId`. Use `AsNoTracking()` and projections to DTOs on every read.
- Fingerprint static assets with `MapStaticAssets()` (.NET 9+), which serves them with compression and immutable caching.
- Serve images as WebP, lazy-load them, and set explicit `width`/`height` to keep CLS low.
- Sizing: a 4 vCPU / 8 GB VPS (\~₹1,500–2,500 per month in India or Singapore regions) will comfortably serve millions of monthly page views with this cache setup. Start on 2 vCPU / 4 GB.
- Load-test before launch with `k6` against uncached URLs (cache-busting query string) to find your origin ceiling.

## Security and abuse protection

The main threats are content scrapers, hot-linking of your PDFs, and brute force on `/admin`. Data breaches are a smaller risk because public pages hold no personal data.

- **Origin lock-down.** The VPS firewall (ufw) accepts 80/443 only from Cloudflare IP ranges, and SSH only by key on a non-default port. Use Cloudflare Authenticated Origin Pulls or a Cloudflare Tunnel (`cloudflared`) so the origin IP is never exposed.
- **Rate limits.** Use Cloudflare rate-limiting rules on `/search`, `/api/*` and `/mock-test/*/start`, plus ASP.NET Core's `AddRateLimiter` (a fixed window per IP read from `CF-Connecting-IP`) as a backstop.
- **Scrapers.** Turn on Cloudflare Bot Fight Mode. Add a hot-link rule on `files.` that allows only your domain as referer, with an exception for empty referers so direct downloads still work.
- **App hardening.** Configure `ForwardedHeaders` correctly, and turn on antiforgery tokens on every htmx POST (send the token via `hx-headers` from a meta tag). Add a strict CSP with no `unsafe-eval`: use Alpine's CSP build, avoid htmx `hx-on` inline handlers, and set `htmx.config.allowEval = false`. Also add HSTS and `X-Content-Type-Options`.
- **Rich-text bodies.** Sanitise admin HTML with HtmlSanitizer on save, even though only you write it.
- **Secrets.** Keep R2 keys and the Cloudflare API token in a systemd `EnvironmentFile` with 600 permissions, never in `appsettings.json`. Give the app an R2 token scoped to the content bucket and Litestream a separate token for the backup bucket.
- **Updates.** Turn on `unattended-upgrades`. Patch .NET on Microsoft's monthly Patch Tuesday cadence.

## VPS deployment, backups and monitoring

Deploy with GitHub Actions and systemd. There's no need for Docker or Kubernetes on one box, and it adds a layer to debug.

Server layout:

- Run Ubuntu 24.04 LTS on a VPS in Mumbai or Singapore (closest to Indian students).
- Install the .NET 10 ASP.NET Core runtime from Microsoft's apt feed, or publish self-contained (`-r linux-x64 --self-contained`) to skip runtime installs.
- Use `/srv/site/releases/{timestamp}/` plus a `current` symlink, with the database at `/srv/site/data/site.db`, outside the release folders.
- Run `site.service` (Kestrel on 127.0.0.1:5000) and `litestream.service` as systemd units with `Restart=always`. Put Caddy on 443 with a Cloudflare Origin certificate.

Deploy pipeline (GitHub Actions on push to `main`):

1. Build, run tests, `dotnet publish -c Release`, build Tailwind with the standalone CLI.
2. Copy the release over `rsync` via SSH to a new release folder.
3. Run EF Core migrations as an idempotent bundle (`dotnet ef migrations bundle`) against the live DB. Keep migrations additive so the old release keeps working.
4. Flip the symlink, run `systemctl restart site`, hit `/healthz`, and roll the symlink back if it fails. Expect 1–3 seconds of downtime per restart, which Cloudflare's cached pages hide.

Backups (the part solo developers skip and regret):

- Litestream streams WAL changes continuously to the private R2 bucket, with a recovery point in seconds, and restores to any timestamp. ([Litestream to R2 guide](https://autokaam.pages.dev/tutorials/litestream-sqlite-cloudflare-r2-disaster-recovery/))
- Litestream is a separate process and can stop independently, so alert on it: a cron job checks the newest replica timestamp every 15 minutes. ([Fly.io on Litestream](https://fly.io/blog/litestream-revamped/))
- Take a nightly `VACUUM INTO` snapshot to R2 as well, kept 30 days, as a second independent copy.
- Run a monthly restore drill on a throwaway VPS. A backup you haven't restored is not a backup.
- Turn on R2 object versioning or lifecycle rules on the content bucket so a bad admin delete is recoverable.

Monitoring on a solo budget:

- Uptime: Better Stack or UptimeRobot free tier on `/healthz`, plus a deep URL.
- Errors and logs: Serilog to rolling files plus Seq (self-hosted, free single-user) or Sentry's free tier.
- Traffic and SEO: Cloudflare Web Analytics, Google Search Console and Bing Webmaster Tools from day one.
- Disk alert at 80%. SQLite plus logs grow quietly.

## Monetisation

Display ads pay for this category of site, but Indian education RPMs are low, so revenue depends on volume. Plan the ad slots into the layout from day one so adding them later doesn't wreck CLS.

| Stream | When | Implementation note |
| --- | --- | --- |
| Google AdSense | After about 50 quality pages and some organic traffic | Reserve fixed-height slots (in-content after the intro, sidebar on desktop, sticky footer on mobile). Load ads after user interaction or idle to protect LCP. |
| Premium ad network (Ezoic, Mediavine-style) | Once traffic passes the network's threshold | Usually lifts RPM well above AdSense. Test the effect on Core Web Vitals. |
| Ad-free / premium tier | Phase 3, with accounts | Razorpay subscriptions: unlimited mock tests, test analytics, no ads. |
| Paid test series | Phase 3 | Exam-specific packs (CUET, NEET) built on the same `Test` engine. |
| Affiliate | Any time | Book links (Amazon or Flipkart) on solution pages for the matching textbook. |

The ad code goes in one Razor partial behind a feature flag, so you can switch networks without touching templates.

## Roadmap

Ship a public CBSE 6–12 MVP at week 10, then layer on mock tests and revenue, then accounts. The weeks assume full-time solo work. Stretch them about 1.5× if you're also running client work.

&#91;embedded content: roadmap · 4 phases, 1 launch gate\]

Only pass the launch gate when 500+ published pages have original intros, Core Web Vitals pass on mobile, and a Litestream restore has been tested. Launching thin hurts indexing for months. Keep loading content in parallel from week 4: aim for 30–50 pages a day once the bulk importer works.

## Risks

The biggest risk is content, not code. Guide-book solutions and re-hosted publisher PDFs can bring copyright takedowns, AdSense account bans and Google de-indexing. This is not legal advice; check with a lawyer before you host third-party material.

| Risk | Likelihood | Mitigation |
| --- | --- | --- |
| Copyright claims on guide-book solutions (RD Sharma, TS Grewal etc.) or publisher sample papers | High | Write original solutions and worksheets. Link to official sources rather than re-hosting them. Keep a DMCA/takedown page and process. |
| Re-hosting NCERT textbooks | Medium | NCERT publishes the books free on its own site. Link to or embed from the official source and check NCERT's current terms before re-hosting. |
| Thin or duplicate content penalties | High | Original intros per page, no auto-generated pages without content, `noindex` on empty listings. |
| Producing content fast enough alone | High | Bulk importer from day one. Hire subject freelancers or teachers on per-page rates. Use AI-assisted drafting with human checking for MCQ explanations. |
| SQLite file corruption or VPS loss | Low | WAL mode, Litestream, nightly snapshots, monthly restore drill. |
| Single-writer limit | Low | Only matters once logged-in users write heavily. The exit path is moving `TestAttempt` to a second SQLite file, then to PostgreSQL via EF Core if ever needed. |
| Competing with entrenched sites | High | Win on niches first (one board, one class band), speed, search and better MCQ explanations. |

## Sources

- [StudiesToday homepage](https://www.studiestoday.com/) – navigation, content types, URL patterns
- [Announcing .NET 10](https://devblogs.microsoft.com/dotnet/announcing-dotnet-10/) – LTS until November 2028
- [SQLite FTS5 extension](https://sqlite.org/fts5.html)
- [EF Core + SQLite FTS5 sample](https://www.github.com/VahidN/EFCoreSQLiteFTS)
- [Litestream to Cloudflare R2](https://autokaam.pages.dev/tutorials/litestream-sqlite-cloudflare-r2-disaster-recovery/)
- [Litestream: Revamped (Fly.io)](https://fly.io/blog/litestream-revamped/)

VPS prices and ad-network thresholds are approximate and change often. Check them when you buy.
