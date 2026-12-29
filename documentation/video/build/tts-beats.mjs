// Makes the slideshow video's voice-over with the same Gemini voice as the screen-recorded demo
// (demo/voiceover.json: voice, model, style prompt, Google project). One clip per beat in beats.json,
// saved as ../audio/beat-01.wav ... so build.py picks them up and re-times the pictures to the audio.
//
//   node build\tts-beats.mjs                 make every clip that is missing or whose line has changed
//   node build\tts-beats.mjs --only=5,9,12   only those beat numbers (the # column of narration.md)
//   node build\tts-beats.mjs --force         redo clips that already exist
//   node build\tts-beats.mjs --dry           list what would be made; no token, no network
//
// Credentials: set GOOGLE_TTS_API_KEY (the key's own project is billed; Cloud Text-to-Speech must be enabled on it),
// or sign in with gcloud (then the project in demo\voiceover.json is used, and your account needs access to it).
// audio\manifest.json remembers the line each clip was made from, so an edited line is redone on the
// next run and a re-run with nothing changed costs nothing.
import fs from 'node:fs'
import path from 'node:path'
import crypto from 'node:crypto'
import { execSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
const videoDir = path.resolve(here, '..')
const audioDir = path.join(videoDir, 'audio')
const voFile = path.resolve(videoDir, '..', '..', 'demo', 'voiceover.json')
if (!fs.existsSync(voFile)) throw new Error(`Voice settings not found: ${voFile}`)
const vo = JSON.parse(fs.readFileSync(voFile, 'utf8'))
const beats = JSON.parse(fs.readFileSync(path.join(here, 'beats.json'), 'utf8')).beats

const args = process.argv.slice(2)
const force = args.includes('--force')
const dry = args.includes('--dry')
const only = args.find((a) => a.startsWith('--only='))?.slice(7).split(',').map(Number)

// What the voice should say. Gemini reads plain text, so respell the words it would run together.
const spoken = (t) => t.replace(/\bLocumTenens\b/g, 'Locum Tenens').replace(/\bCV\b/g, 'C V')
const hash = (t) => crypto.createHash('sha1').update(t).digest('hex').slice(0, 12)

const manifestFile = path.join(audioDir, 'manifest.json')
const manifest = fs.existsSync(manifestFile) ? JSON.parse(fs.readFileSync(manifestFile, 'utf8')) : {}

const key = process.env.GOOGLE_TTS_API_KEY
const bearer = !dry && !key ? execSync('gcloud auth print-access-token', { encoding: 'utf8' }).trim() : null
const url = 'https://texttospeech.googleapis.com/v1/text:synthesize' + (key ? `?key=${key}` : '')
const project = process.env.GOOGLE_CLOUD_PROJECT || vo.project

let made = 0, kept = 0, chars = 0
for (const [i0, b] of beats.entries()) {
  const n = i0 + 1
  if (only && !only.includes(n)) continue
  const name = `beat-${String(n).padStart(2, '0')}`
  const file = path.join(audioDir, `${name}.wav`)
  const text = spoken(b.narration)
  const h = hash(text)
  const upToDate = fs.existsSync(file) && manifest[name]?.hash === h
  if (!force && upToDate) { kept++; continue }
  const why = !fs.existsSync(file) ? 'new' : manifest[name]?.hash !== h ? 'line changed' : 'forced'
  console.log(`${name}  ${b.id.padEnd(10)} ${text.split(/\s+/).length} words  (${why})`)
  if (dry) continue
  const res = await fetch(url, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      ...(bearer ? { Authorization: `Bearer ${bearer}` } : {}),
      ...(bearer && project ? { 'X-Goog-User-Project': project } : {}), // an API key brings its own project
    },
    body: JSON.stringify({
      input: { text, prompt: vo.voice.stylePrompt },
      voice: { languageCode: vo.voice.languageCode, name: vo.voice.name, modelName: vo.voice.modelName },
      audioConfig: { audioEncoding: 'LINEAR16', sampleRateHertz: 24000 },
    }),
  })
  if (!res.ok) throw new Error(`TTS ${name}: ${res.status} ${await res.text()}`)
  fs.mkdirSync(audioDir, { recursive: true })
  fs.writeFileSync(file, Buffer.from((await res.json()).audioContent, 'base64'))
  manifest[name] = { hash: h, id: b.id }
  fs.writeFileSync(manifestFile, JSON.stringify(manifest, null, 1))
  made++; chars += text.length
}
console.log(dry ? `\nDry run: nothing sent. ${kept} up to date.` : `\n${made} clip(s) made (${chars} characters sent), ${kept} up to date. Next: python build\\build.py --captions`)
