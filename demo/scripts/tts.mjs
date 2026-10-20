// Builds Google Cloud Text-to-Speech SSML from voiceover.json and, unless --ssml-only, synthesizes MP3s.
//   node scripts/tts.mjs --ssml-only        write voiceover/ssml/<Cut>/<scene>.ssml (paste into the TTS console)
//   node scripts/tts.mjs                    also write audio/<Cut>/<scene>.mp3 (needs credentials)
// Credentials: GOOGLE_TTS_API_KEY, or a gcloud login (uses `gcloud auth print-access-token`).
import fs from 'node:fs'
import path from 'node:path'
import { execSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const vo = JSON.parse(fs.readFileSync(path.join(root, 'voiceover.json'), 'utf8'))
const scenes = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'))
const ssmlOnly = process.argv.includes('--ssml-only')

const ssml = (inner) => `<speak>\n  <p><s>${inner}</s></p>\n</speak>\n`
const esc = (s) => s.replace(/&/g, '&amp;').replace(/<(?!\/?sub)/g, '&lt;')

async function token() {
  if (process.env.GOOGLE_TTS_API_KEY) return null
  return execSync('gcloud auth print-access-token', { encoding: 'utf8' }).trim()
}

// Chirp 3 HD voices take plain text (no SSML), so <sub alias=...> becomes its alias.
const chirp = !!vo.voice.modelName || /Chirp3/i.test(vo.voice.name) // Gemini and Chirp voices take plain text, not SSML
const plain = (t) => t.replace(/<sub alias="([^"]*)">[^<]*<\/sub>/g, '$1')
const auth = ssmlOnly ? null : await token()
const url = 'https://texttospeech.googleapis.com/v1/text:synthesize' + (process.env.GOOGLE_TTS_API_KEY ? `?key=${process.env.GOOGLE_TTS_API_KEY}` : '')
const index = []

for (const [cut, lines] of Object.entries(vo.cuts)) {
  const { durations } = scenes.cuts[cut]
  let start = 0
  for (const sc of scenes.cuts[cut].scenes) {
    const text = lines[sc]
    const dur = durations[sc]
    if (text) {
      const dir = path.join(root, 'voiceover', 'ssml', cut)
      fs.mkdirSync(dir, { recursive: true })
      const doc = ssml(esc(text))
      fs.writeFileSync(path.join(dir, `${sc}.ssml`), doc)
      const words = text.replace(/<[^>]+>/g, '').split(/\s+/).length
      index.push({ cut, scene: sc, start, maxSeconds: dur, words, wordsPerSecond: +(words / dur).toFixed(2) })
      if (!ssmlOnly) {
        const res = await fetch(url, {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            ...(auth ? { Authorization: `Bearer ${auth}` } : {}),
            ...((process.env.GOOGLE_CLOUD_PROJECT || vo.project) ? { 'X-Goog-User-Project': process.env.GOOGLE_CLOUD_PROJECT || vo.project } : {}),
          },
          body: JSON.stringify({
            input: vo.voice.modelName ? { text: plain(text), prompt: vo.voice.stylePrompt } : chirp ? { text: plain(text) } : { ssml: doc },
            voice: { languageCode: vo.voice.languageCode, name: vo.voice.name, ...(vo.voice.modelName ? { modelName: vo.voice.modelName } : {}) },
            audioConfig: vo.voice.modelName ? { audioEncoding: 'LINEAR16', sampleRateHertz: 24000 } : { audioEncoding: 'MP3', speakingRate: vo.voice.speakingRate, sampleRateHertz: 44100 },
          }),
        })
        if (!res.ok) throw new Error(`TTS ${cut}/${sc}: ${res.status} ${await res.text()}`)
        const out = path.join(root, 'audio', cut)
        fs.mkdirSync(out, { recursive: true })
        fs.writeFileSync(path.join(out, `${sc}.${vo.voice.modelName ? 'wav' : 'mp3'}`), Buffer.from((await res.json()).audioContent, 'base64'))
      }
    }
    start += dur
  }
}
fs.writeFileSync(path.join(root, 'voiceover', 'index.json'), JSON.stringify(index, null, 2))
for (const r of index) console.log(`${r.cut.padEnd(9)} ${r.scene}  start ${String(r.start).padStart(4)} s  max ${r.maxSeconds} s  ${r.wordsPerSecond} words/s${r.wordsPerSecond > 2.4 ? '  TOO FAST' : ''}`)
