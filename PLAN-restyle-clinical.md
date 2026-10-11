# Plan: re-style the website to the Clinical direction

Companion to `PLAN.md`, `PLAN-update-search-and-site.md` and `PLAN-easy-wins.md`. None of those files changes. This plan covers the look and the marketing copy of `src/Nullref.NpiData.Website` only: no API, importer or database work.

Read order: `C:\code\standards.md`, `src/AGENTS.md`, `src/Nullref.NpiData.Website/AGENTS.md`, then this file. If this plan and the standard disagree, **stop and ask**.

**Reference design:** direction **C · Clinical** on the design canvas "NPI Data Website Redesign" (artboard `Clinical.dc.html`). It is a homepage mock only. Every other page is re-styled from its tokens and patterns as described below.

---

## 0. Principles

All principles in `PLAN-easy-wins.md` §0 still apply. The ones that bear on copy:
- Absent is not negative.
- Every section carries its date.
- Neutral presentation.
- Still no accounts.

Additions:

1. **Tokens, not hex.** The re-style is mostly a rewrite of the token blocks in `src/index.css`. Components keep reading `var(--color-*)`; `theme.test.ts` still forbids hex outside the two token blocks.
2. **Re-skin, not re-architect.** Routes, data hooks, `providerView`, `searchParams` and the URL contract do not change. Class names may be renamed only where a component's markup changes anyway.
3. **No copy that outruns the product.** The mock has placeholder claims (`[N] customers`, "Book a demo", "Provider verification for credentialing"). None ships until R-D2 and R-D3 are decided.
4. **Both themes stay.** The mock is light only. Dark mode is kept, with a Clinical dark palette (R-D4).
5. **AA everywhere.** Every new text/background pair is added to `theme.test.ts`, in both themes, before it is used.

---

## 1. Decisions to confirm

| # | Decision | Recommendation |
|---|---|---|
| R-D1 | Scope | All routes get the new tokens, header and footer (R1–R2). Home is rebuilt to the mock (R3). Search, provider, facility, shortage map, About and Documentation get a styling pass only (R4–R5). |
| R-D2 | Positioning: "verification" | The current footer and About page say **"This is a lookup tool, not a credential verification service."** `PLAN-easy-wins.md` W-D8 holds bulk verify back until legal review of the FCRA question. **Recommendation:** keep the mock's layout but rewrite the hero and the Credentialing card so they don't promise verification. Suggested hero: "Every U.S. provider, with the public record beside it." Revisit after W-D8. |
| R-D3 | Sales elements | "Book a demo", "Talk to us about … pricing" and the `[N] customers` stat assume a sales motion that does not exist (no accounts, no pricing). **Recommendation:** ship with "Search providers" and "Read the API docs" as the two calls to action, and replace the fourth stat with a live one: "Sources dated" or the registry's as-of date from `useLatestImport`. Add a Contact link to the footer only if a real address exists. |
| R-D4 | Dark mode | Keep it. New dark palette: navy-black ground (about `#0B1220`), panels about `#121B2B`, the same teal accent lifted for contrast. `theme.test.ts`'s "keeps the dark palette" test is rewritten to assert the new values. |
| R-D5 | Fonts | **Instrument Sans** (400–700) for both display and body, replacing Inter and Inter Tight. **Keep JetBrains Mono** for NPIs, taxonomy and HCPCS codes, and code blocks. One Google Fonts request, `display=swap`. |
| R-D6 | Brand name | The site says "NPI Registry Lookup" and the mock says "NPI Data". **Recommendation:** "NPI Data" in the header, `<title>`, footer and JSON-LD, which matches the domain. Page `<title>`s from `useDocumentMeta` change with it. |
| R-D7 | Logo | The mock's ring-and-cross mark. **Note:** a plain cross reads as medical-care branding. Recommend the ring with an "N" monogram or a check, drawn in `public/favicon.svg` and inline in `Header`. |
| R-D8 | Shortage map ramp | Keep the ramp's structure (5 steps, lightness order, both themes). Re-tune hues from mint-to-indigo to pale teal to navy so the map matches the brand. `shortageMap.test.ts` must still pass unchanged. |
| R-D9 | PDF profile | `providerPdf.ts` has its own RGB palette (jsPDF cannot read CSS variables). Update it to navy and teal in the same release so the PDF matches the site. |
| R-D10 | Sample provider card on Home | The mock shows a made-up provider. **Do not ship a fake record.** Replace it with a static, clearly labelled diagram of a record's sections ("Registry", "Medicare", "License board", "Exclusions", "Training", each with "Source: …, as of …"), or with a real record fetched by a fixed NPI the owner chooses. |

---

## 2. Design tokens (R1)

Rewrite both token blocks in `src/index.css`. Keep every **token name** that components use, so the change is a value swap. Retire the names that only existed for the HireHub look once nothing references them.

### 2.1 Light (`:root`)

| Token | Now | Clinical | Role |
|---|---|---|---|
| `--color-bg` | `#f6f6fc` | `#F3F6FA` | page ground |
| `--color-bg-deep` | `#ecebf8` | `#E8EEF5` | footer, code |
| `--color-surface` | `#ffffff` | `#FFFFFF` | cards, forms |
| `--color-surface-raised` | `#f0f0fa` | `#F3F6FA` | inputs, inner panels |
| `--color-border` | `#dcdcf0` | `#DEE5EE` | card borders |
| `--color-border-strong` | `#bdbfe0` | `#C5D0DE` | input borders |
| `--color-ink` | `#12132a` | `#0E1B2C` | text |
| `--color-ink-muted` | `#4d4f72` | `#475569` | secondary text |
| `--color-primary` | `#5b4cf0` | `#0A6E8F` | buttons, the search submit |
| `--color-primary-hover` | `#4a3bde` | `#085A75` | |
| `--color-link` | `#4a3bde` | `#0A5C8A` | links |
| `--color-accent` | `#086b49` | `#15803D` | "good"/"active" only (status badge) |
| **new** `--color-brand` | | `#0B2545` | header band, step numbers, CTA band |
| **new** `--color-on-brand` | | `#FFFFFF` | |
| **new** `--color-on-brand-muted` | | `#CBD8E8` | hero sub-copy, stat labels |
| **new** `--color-brand-tile` | | `#FFFFFF14` | stat tiles on the band |
| **new** `--color-brand-tile-border` | | `#FFFFFF2E` | |
| **new** `--color-icon-tile` | | `#E3F1F7` | feature icon squares |
| **new** `--color-shadow-card` | | `#0E1B2C59` | the floating search card |

The supporting brights (`amber`, `pink`, `sky`, `violet`) stay for avatars and specialty chips, darkened where needed. The Clinical look uses them sparingly: avatars only, never section accents.

**Retire after R3/R4:** `--color-hero-gradient`, `--color-number-gradient`, `--color-brand-end`, `--color-glow-*`, `--color-wash-*`, `--color-band-start`/`-end`, `--color-shadow-mint`. Clinical uses flat fills: no gradients, no glows. Remove their rows from `theme.test.ts` at the same time.

### 2.2 Dark (`[data-theme='dark']`)

Ground `#0B1220`, surface `#121B2B`, raised `#1A2537`, border `#26334A`, ink `#EEF2F8`, muted `#9AA8BD`, primary `#2BA3C7` with `--color-on-primary` `#04121A`, link `#6CC3E0`, brand `#0E2A4D` (the band stays a distinct navy above the ground). Final values are whatever passes the tests; these are starting points.

### 2.3 Shape and type

| Token | Now | Clinical |
|---|---|---|
| `--radius` | `14px` | `16px` (cards) |
| `--radius-small` | `9px` | `10px` (inputs, buttons) |
| **new** `--radius-pill` | | `999px` (header CTA, badges) |
| `--font` | Inter | `'Instrument Sans', system-ui, sans-serif` |
| `--font-display` | Inter Tight | same as `--font`, weight 700, `letter-spacing: -0.02em` |
| `--font-mono` | JetBrains Mono | unchanged |

Type scale (from the mock): h1 `clamp(40px, 5vw, 62px)`/1.05, h2 40px/1.1, h3 20px, body 16px/1.55, lead 19px. Content max width 1240px with 24px gutters (now: check `.container`).

### 2.4 Files

- `src/index.css`: both token blocks.
- `index.html`: font `<link>` (Instrument Sans, JetBrains Mono); `theme-color` meta and the inline script's two values (`#0B1220` dark, `#0B2545` light, so the mobile browser bar matches the header band). `theme.ts` stays in step.
- `public/favicon.svg`: the new mark (R-D7).
- `src/lib/theme.test.ts`: new pairs (below), rewritten dark-palette test, retired rows removed.

New contrast pairs to add, both themes: `on-brand`/`brand`, `on-brand-muted`/`brand`, `on-brand`/(`brand-tile` over `brand`), `link`/`surface-raised`, `ink`/`icon-tile`, `primary`/`icon-tile` (icons are 3:1 only; mark them as non-text).

**Done when:** `npm run verify` passes with the new tokens and no component changed. The whole site has the Clinical palette and fonts on the existing layouts.

---

## 3. Shell: header and footer (R2)

`components/Header.tsx`
- Full-width `--color-brand` band. Mark plus "NPI Data" on the left. Nav: Provider search, Shortage map, API docs (`/documentation`), About the data (`/about`). `ThemeToggle` on the right.
- The CTA becomes a white pill: "Search providers" (R-D3).
- On Home the band continues into the hero (one band). On other routes it is the header alone. Add a `Header` prop or a route check, with no duplicate markup.
- Under 760px the nav wraps below the brand row (no hamburger needed for four links). Touch targets ≥ 44px.
- `NavLink` active state: a 2px `--color-on-brand` underline, not a colour change alone.

`components/Footer.tsx`
- White surface, top border, three columns as now. The disclaimer keeps its meaning: "Not affiliated with or endorsed by CMS or HHS". The verification sentence stays unless R-D2 changes it.

**Done when:** every route renders the new shell in both themes. The smoke script passes. `HomeRouting.test.tsx` and `ThemeToggle.test.tsx` pass.

---

## 4. Home page (R3)

Rebuild `pages/HomePage.tsx` to the mock's sections, in this order. Reuse what exists; the data logic in `lib/home.ts` and `useCountUp` stays.

| # | Section | Built from | Notes |
|---|---|---|---|
| 1 | Hero on the brand band | `.hero` | h1 + lead on the left; a 2×2 stat grid on the right fed by the existing live stats (`useCountUp`). The fourth tile per R-D3. Remove `hero-pulse` (the animated trace) and the mint highlight span. |
| 2 | Floating search card | the hero form | Overlaps the band by 72px. Three labelled fields: "Provider name or NPI", "Specialty" (`TaxonomyPicker`), "Near ZIP code". The submit goes to `/search` with `searchParams` exactly as now. A ten-digit NPI still routes straight to `/provider/:npi` (`HomeRouting.test.tsx`). |
| 3 | Popular searches | `POPULAR_SEARCHES` chips | Moved under the card as a single row of links. |
| 4 | Solutions by team | `.features` | Three cards: Credentialing (wording per R-D2), Network adequacy (links to `/shortage-areas`), Health-tech platforms (links to `/documentation`). Inline stroke icons, no emoji. |
| 5 | How it works | new | Three numbered steps + the record diagram (R-D10). The step-3 button links to the About page's PDF note, not a fake download. |
| 6 | The data | `.data-groups` | Kept, re-styled as a compact table of source, publisher and as-of date (`SourceNote` data). |
| 7 | Common questions | `.callout` content | `<details>`: Where does the data come from, Do you rate providers (no), How current is it (live date from `useLatestImport`, never a hard-coded schedule), What is an NPI. |
| 8 | Closing band | `.api-band` | Brand-coloured rounded band: "Search providers" + "Read the API docs". The existing code sample moves to `/documentation` if it no longer fits. |

**Done when:** `HomePage.test.tsx` is updated and passes. Smoke renders pass. The page works at 375px with no horizontal scroll.

---

## 5. Inner pages (R4)

A styling pass. Markup changes only where noted.

- **Search** (`SearchPage`, `FilterPanel`, `ResultsList`, `Pager`): white filter panel with `--color-border` cards per `<details>` section; result cards on surface with 16px radius; sort pills become outlined pills, with the active one filled `--color-primary`. Specialty chips keep the brights as avatar and chip tints only.
- **Provider** (`ProviderPage`, `StatusBadge`, `ExclusionBanner`, `SourceNote`): title block on surface (not the brand band). Panels are cards in a two-column grid ≥ 1024px. `StatusBadge` Active uses the accent green pill as in the mock. The exclusion banner keeps `--color-danger` and its factual wording, untouched. `SourceNote` in muted 13px under each panel.
- **Facility**: same card treatment as Provider.
- **Shortage map** (`ShortageMapPage`, `CountyPanel`, `ShortageLegend`, `ShortageTable`): the ramp per R-D8. The panel and bottom sheet take the card radius and shadow. The map colours are re-read from tokens already, so there are no map code changes.
- **About** and **Documentation**: the prose column at 72ch, h2 in the display style, code blocks on `--color-bg-deep` in mono.
- **Not found**: a centred card with "Search providers".

**Done when:** each page has been checked in both themes at 375px, 768px and 1440px. `npm run verify` passes.

---

## 6. PDF and meta (R5)

- `lib/providerPdf.ts`: swap the RGB palette for navy `#0B2545`, teal `#0A6E8F` and ink `#0E1B2C`. Re-check the PDF page by page as images, as was done for the first build (see `AGENTS.md`).
- `lib/structuredData.ts`, `useDocumentMeta`: the brand name per R-D6. `structuredData.test.ts` updated.
- Open Graph image: none exists today; out of scope unless asked.

---

## 7. Order and size

R1 tokens → R2 shell → R3 home → R4 inner pages → R5 PDF and meta. Each phase is one PR and leaves `npm run verify` green.

R1 alone ships a coherent site, because every component already reads tokens. R3 is the largest piece: about 240 lines of `HomePage.tsx` rewritten, plus its CSS. Expect roughly 600–900 changed lines of the 1,963 in `index.css` across R1–R4, most of them in the hero, features and API-band rules.

---

## 8. Tests

- `theme.test.ts`: new pairs (§2.4), rewritten dark assertions, retired tokens removed. Still checks "no hex outside the token blocks".
- `shortageMap.test.ts`: unchanged, must pass with the new ramp.
- `HomePage.test.tsx`, `HomeRouting.test.tsx`: updated for the new structure. NPI routing behaviour unchanged.
- Smoke: all 71 renders.
- Manual: both themes × 375 / 768 / 1440 on every route, keyboard-only pass of header, search card and FAQ, PDF image check.

---

## 9. After the work

Update `src/Nullref.NpiData.Website/AGENTS.md` (the token description in **Layout**, which still describes the HireHub palette and Inter fonts, and the test count) and `src/AGENTS.md`, as the master rules require.
