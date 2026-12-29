// Builds the Gemini text-to-speech requests from voiceover.json and, unless --ssml-only, synthesizes the clips.
//   node scripts/tts.mjs --ssml-only     write voiceover/ssml/<Cut>/<scene>.ssml and voiceover/index.json, no network, no token
//   node scripts/tts.mjs                 also write audio/<Cut>/<scene>.wav (needs credentials)
//   --cut=Site                           only that cut (Site or HireHub)
//   --only=s5,s7                         only those scenes
//   --force                              redo clips that already exist (the default keeps them, so a re-run costs nothing)
// Credentials: GOOGLE_TTS_API_KEY, or a gcloud login (uses `gcloud auth print-access-token`).
// Same call as the npidata.cc demo: Google Cloud Text-to-Speech with the Gemini model named in voiceover.json.
import fs from 'node:fs'
import path from 'node:path'
import { execSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const vo = JSON.parse(fs.readFileSync(path.join(root, 'voiceover.json'), 'utf8'))
const scenes = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'))
const args = process.argv.slice(2)
const ssmlOnly = args.includes('--ssml-only')
const force = args.includes('--force')
const cutFilter = args.find((a) => a.startsWith('--cut='))?.slice(6)
const onlyScenes = args.find((a) => a.startsWith('--only='))?.slice(7).split(',')

const ssml = (inner) => `<speak>\n  <p><s>${inner}</s></p>\n</speak>\n`
const esc = (s) => s.replace(/&/g, '&amp;').replace(/<(?!\/?sub)/g, '&lt;')

async function token() {
  if (process.env.GOOGLE_TTS_API_KEY) return null
  return execSync('gcloud auth print-access-token', { encoding: 'utf8' }).trim()
}

// Gemini and Chirp voices take plain text (no SSML), so <sub alias=...> becomes its alias.
const gemini = !!vo.voice.modelName
const chirp = gemini || /Chirp3/i.test(vo.voice.name)
const plain = (t) => t.replace(/<sub alias="([^"]*)">[^<]*<\/sub>/g, '$1')
const auth = ssmlOnly ? null : await token()
const url = 'https://texttospeech.googleapis.com/v1/text:synthesize' + (process.env.GOOGLE_TTS_API_KEY ? `?key=${process.env.GOOGLE_TTS_API_KEY}` : '')
const project = process.env.GOOGLE_CLOUD_PROJECT || vo.project
const index = []
let made = 0, kept = 0, chars = 0

for (const [cut, lines] of Object.entries(vo.cuts)) {
  if (cutFilter && cut !== cutFilter) continue
  const { durations } = scenes.cuts[cut]
  let start = 0
  for (const sc of scenes.cuts[cut].scenes) {
    const text = lines[sc]
    const dur = durations[sc]
    if (text && (!onlyScenes || onlyScenes.includes(sc))) {
      const dir = path.join(root, 'voiceover', 'ssml', cut)
      fs.mkdirSync(dir, { recursive: true })
      const doc = ssml(esc(text))
      fs.writeFileSync(path.join(dir, `${sc}.ssml`), doc)
      const spoken = plain(text).replace(/<[^>]+>/g, '')
      const words = spoken.split(/\s+/).length
      index.push({ cut, scene: sc, start, maxSeconds: dur, words, wordsPerSecond: +(words / dur).toFixed(2) })
      if (!ssmlOnly) {
        const out = path.join(root, 'audio', cut)
        const file = path.join(out, `${sc}.${gemini ? 'wav' : 'mp3'}`)
        if (!force && fs.existsSync(file)) {
          kept++
        } else {
          const res = await fetch(url, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              ...(auth ? { Authorization: `Bearer ${auth}` } : {}),
              ...(project ? { 'X-Goog-User-Project': project } : {}),
            },
            body: JSON.stringify({
              input: gemini ? { text: plain(text), prompt: vo.voice.stylePrompt } : chirp ? { text: plain(text) } : { ssml: doc },
              voice: { languageCode: vo.voice.languageCode, name: vo.voice.name, ...(gemini ? { modelName: vo.voice.modelName } : {}) },
              audioConfig: gemini ? { audioEncoding: 'LINEAR16', sampleRateHertz: 24000 } : { audioEncoding: 'MP3', speakingRate: vo.voice.speakingRate, sampleRateHertz: 44100 },
            }),
          })
          if (!res.ok) throw new Error(`TTS ${cut}/${sc}: ${res.status} ${await res.text()}`)
          fs.mkdirSync(out, { recursive: true })
          fs.writeFileSync(file, Buffer.from((await res.json()).audioContent, 'base64'))
          made++
          chars += spoken.length
        }
      }
    }
    start += dur
  }
}
fs.writeFileSync(path.join(root, 'voiceover', 'index.json'), JSON.stringify(index, null, 2))
for (const r of index) console.log(`${r.cut.padEnd(8)} ${r.scene.padEnd(4)} start ${String(r.start).padStart(4)} s  max ${String(r.maxSeconds).padStart(2)} s  ${r.words} words  ${r.wordsPerSecond} words/s${r.wordsPerSecond > 2.4 ? '  TOO FAST' : ''}`)
if (!ssmlOnly) console.log(`\n${made} clip(s) made (${chars} characters sent), ${kept} kept. Use --force to redo.`)
