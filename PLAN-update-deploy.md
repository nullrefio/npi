# Plan update: single-host deployment, everything public

Companion to `PLAN.md` (unchanged). It **replaces step 15 (Deploy)**, the Swagger sentence in **step 10, item 1** and the CORS item (**step 10, item 4**). Where this file and those disagree, this file wins.

**Decided:** the website, the API and Swagger UI are all public, in every environment, all the time. No login, no key, no IP allow-list, no environment or config switch hides any of them.

## 1. One domain, one port, one app server

In production the website and the API are served by the **same process** (`Nullref.NpiData.RestApi`, Kestrel). There is no second server, no second port and no second domain. `xyz.com` serves all of:

| URL | What |
|---|---|
| `https://xyz.com/` , `/search`, `/provider/1234567893`, `/about` | The React site (static files, SPA routes) |
| `https://xyz.com/api/v1/...` | The REST API |
| `https://xyz.com/api/swagger` | Swagger UI |

Consequences:
- The browser sees one origin, so the website itself needs no CORS. In development the Vite dev server proxies `/api` to the RestApi port (step 12, item 3). Only dev uses two ports; production uses one.

### How it is built
1. The Docker image is multi-stage: a Node stage runs `npm ci && npm run build` in `Nullref.NpiData.Website`, then the .NET publish stage copies `dist/` into the RestApi's `wwwroot`.
2. `Startup` adds, in this order:
   - `UseStaticFiles()` (serves `index.html`, JS, CSS, assets)
   - controllers and Swagger (`/api/...`)
   - `MapFallbackToFile("index.html")` **last**, so client-side routes like `/provider/:npi` load the SPA on refresh or when shared.
3. **The fallback must never answer `/api/*`.** An unknown `/api/...` URL returns a real 404, not `index.html`.
4. Cache headers: hashed assets under `/assets/` get a long `Cache-Control`; `index.html` gets `no-cache`.

### Ports and TLS
- The container listens on one HTTP port (8080, the .NET image default). Docker publishes it as host port 80, and the public site is on **443** with 80 redirecting to HTTPS.
- Terminate TLS in front of the app: a small reverse proxy on the same host (Caddy or nginx, which also gets the certificate) or the hosting platform's load balancer. It does no routing; it forwards everything to the RestApi. Still one domain, one app.
- Behind that proxy, keep `UseForwardedHeaders` (step 10, item 3) so the per-IP rate limiter sees the real client IP, and so generated URLs are `https://xyz.com/...`.

### Compose (`deploy/docker-compose.yml`)
- `db`: PostgreSQL 16
- `migrate`: the migration runner, runs first and exits
- `app`: RestApi with the website in `wwwroot` (the only service that publishes a port)
- optional `proxy`: Caddy for TLS, if the host has no load balancer

The importer stays a one-off container (or monthly job) with the CSV mounted read-only.

## 2. Public means public

- **Swagger:** `SwaggerInstaller` and its middleware are registered **unconditionally**. No `IsDevelopment()` check, no `Swagger:Enabled` flag. `AllowAuthorization = false` stays. UI at `/api/swagger`; the spec JSON is at the path jacksontherapy's `SwaggerInstaller` uses (confirm when copying, record it in `RestApi/AGENTS.md`). The website links to it from the home page, the About page and the footer.
- **API:** every action keeps `[HasPermissionSkipValidate]` (step 10). No auth, no token.
- **Website:** no login, no environment gate, no "coming soon" mode. `robots.txt` allows crawling, and the site serves a sitemap entry point so provider pages can be indexed.
- **CORS:** a policy that allows **any origin** for `GET` and `POST`, with no credentials and no cookies. This replaces the `Cors:AllowedOrigins` list in step 10, item 4, so third-party websites and browser apps can call the API directly. Allowed headers stay minimal (`Content-Type`).
- **What stays limited:** the per-IP rate limiter (429), `MaxPageSize = 100`, `BatchMaxItems = 100` and the deep-paging cap from `PLAN.md`. They protect the database and don't restrict who may use the service. The rate limit also needs to be generous enough for Swagger "Try it out" and the website (static files and Swagger UI assets don't count against it).
- **Security headers:** `SecurityHeadersMiddleware` (copied from jacksontherapy) may set a CSP that blocks Swagger UI's inline scripts and styles. Verify in a Production-mode run and relax the CSP **only for `/api/swagger`** if needed.

## 3. Step edits, in one place
- Step 10, item 1: "which may also be served in Production since the API is public" becomes "**always served, in every environment**".
- Step 10, item 4 (CORS): replaced by §2 above (any origin, `GET`/`POST`, no credentials).
- Step 15: replaced by §1 above.

## 4. Tests
- `RestApi.Tests`, using a `Production`-environment factory:
  - `GET /api/swagger` returns 200 and the spec JSON is reachable. This guards against someone re-adding an environment check.
  - `GET /api/v1/provider/{npi}` works anonymously from an arbitrary `Origin`, and a CORS preflight from `https://example.org` succeeds.
  - `GET /api/v1/does-not-exist` returns 404, not HTML.
  - `GET /search` and `GET /provider/1234567893` return `index.html` (SPA fallback) when `wwwroot` is present.
- Playwright e2e (step 14) runs against the single-host build too, not only the Vite dev proxy.

## 5. Definition of done additions
- [ ] Production image serves the site, `/api/v1/*` and `/api/swagger` from one container on one port.
- [ ] Website, API and Swagger UI all load anonymously in a Production-mode run, with no environment or config gate anywhere in the code.
- [ ] Any origin can call the API from a browser (CORS test).
- [ ] Unknown `/api/*` URLs return 404, not the SPA.
- [ ] Deviations recorded in `RestApi/AGENTS.md` with "do not fix back": the API serves the website's static files, and CORS allows any origin.
