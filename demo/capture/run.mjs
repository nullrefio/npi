// Usage: node capture/run.mjs [s1 s2 ...]   (no args = all scenes)
import fs from 'node:fs'
import path from 'node:path'
import { launch, Recorder, outRoot, writeMeta, cfg } from './lib.mjs'

const ALL = ['s1', 's2', 'profile', 's5', 's6', 's7', 's8']
const want = process.argv.slice(2).length ? process.argv.slice(2) : ALL
fs.mkdirSync(outRoot, { recursive: true })
const { browser, context } = await launch()
const results = {}
for (const name of want) {
  const mod = await import(`./scenes/${name}.mjs`)
  const page = await context.newPage()
  const rec = new Recorder(page, name)
  const t0 = Date.now()
  try {
    if (mod.mode === 'still') {
      const meta = (await mod.run({ page })) || {}
      console.log(`${name}: still capture ok`)
      continue
    }
    await rec.start()
    const meta = (await mod.run({ page, rec })) || {}
    const info = await rec.stop()
    results[name] = { ...info, target: cfg.cuts.Main60.durations[name], ...meta }
    writeMeta(name, results[name])
    console.log(`${name}: ${info.seconds.toFixed(1)} s (target ${cfg.cuts.Main60.durations[name]} s), ${info.frames} frames, took ${((Date.now() - t0) / 1000).toFixed(0)} s wall`)
  } catch (e) {
    console.error(`${name} FAILED:`, e.message)
    await page.screenshot({ path: path.join(outRoot, `${name}-failure.png`) }).catch(() => {})
    process.exitCode = 1
  } finally {
    await page.close()
  }
}
await browser.close()
