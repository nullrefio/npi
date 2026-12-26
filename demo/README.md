# demo/: the npidata.cc marketing video

A 60 second promo built from source (PLAN-demo-video.md). Nothing here changes the API, importer, database or website.

## Build it

```
cd demo
npm install
npm run capture          # Playwright drives the real site, writes capture/out/
npm run render:all       # Remotion: out/npidata-demo-60s.mp4, -30s, -15s, -30s-square, poster PNG, .srt files
npm run studio           # preview and tweak the compositions
```

Needs Node 22, `ffmpeg`/`ffprobe`, `pdftotext`/`pdftoppm` (poppler) and a Chromium. Set `CHROME_PATH` for the capture (default `/opt/pw-browsers/chromium-1194/chrome-linux/chrome`) and `CHROME_PATH_REMOTION` for the render (a Chromium headless shell) if the defaults are not there. To capture one scene: `node capture/run.mjs s5`. Scene `profile` is the full-page still that scenes 3 and 4 use.

Which site is recorded: `scenes.json` `baseUrl` (default https://npidata.cc); override with `DEMO_BASE_URL`. The records (organization NPI, search chip, NPI list, state) are fixed in `scenes.json`, so a re-capture is identical. Captions are in `captions.json`; the cut lists and scene lengths are in `scenes.json` under `cuts`.

## How it works

- **Capture** (`capture/`): one script per scene. The page is recorded with the Chrome DevTools screencast (page viewport only, no browser window, 1920x1080, light theme). Waits for the live site are cut out of the clip (`rec.pause()`). The cursor path and clicks are logged, not recorded: Remotion draws the cursor, so it is smooth at 30 fps even though the screencast only delivers about 12 fps on a software renderer. Scenes 3 and 4 are one full-page screenshot that Remotion scrolls and zooms. The PDF in scene 5 is the real download (checked for the NPI and "nullref.io") and is rasterized with `pdftoppm`.
- **Guards**: every scene fails the capture if the page shows "localhost" or "127.0.0.1". The authorized-official card (a named person) is blurred on the page and in the PDF image. The demo records are organizations, so no individual's name appears in results or in the list check.
- **Render** (`remotion/`): `Main60`, `Short30`, `Teaser15`, `Square30` share the same scene components. Fonts (Instrument Sans) are bundled in `public/fonts` because the render browser cannot reach Google Fonts through the sandbox proxy.

## Licenses

- Remotion is free for individuals and companies of up to 3 people; a larger company needs a Remotion company license (plan V-D1: confirm before publishing).
- Instrument Sans: SIL Open Font License 1.1 (the site's own font).
- No music is used. If a bed is added, record its license here.

## Outputs

`out/` is git-ignored. Cuts: 60 s main, 30 s (scenes 1, 2, 3, 5, 7, 9), 15 s teaser (1, 3, 5, 9), 1080x1080 square of the 30 s cut, a poster PNG for a `<video poster>`, and a `.srt` per cut.
