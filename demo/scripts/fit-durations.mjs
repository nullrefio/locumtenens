// Sets each Site scene's length in scenes.json to what it needs: the recorded clip, or the voice-over (plus the
// 0.2 s lead), whichever is longer, plus a short tail. Run it after re-shooting a scene or redoing a voice line,
// before `npm run assemble`. Without it, scenes keep their planned (longer) lengths and freeze at the end.
//   node scripts/fit-durations.mjs [--tail=0.6] [--cut=Site]
import fs from 'node:fs'
import path from 'node:path'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'
import { usefulSeconds } from './trim-lib.mjs'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const file = path.join(root, 'scenes.json')
const cfg = JSON.parse(fs.readFileSync(file, 'utf8'))
const arg = (n, d) => process.argv.find((a) => a.startsWith(`--${n}=`))?.split('=')[1] ?? d
const tail = parseFloat(arg('tail', '0.6'))
const cutName = arg('cut', 'Site')
const LEAD = 0.2
const secs = (f) => {
  const r = spawnSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f], { encoding: 'utf8' })
  return r.status === 0 ? parseFloat(r.stdout) : NaN
}
const cut = cfg.cuts[cutName]
for (const s of cut.scenes) {
  const clipFile = path.join(root, 'capture', 'out', `${s}.mp4`)
  const clip = fs.existsSync(clipFile) ? usefulSeconds(clipFile, { keep: cfg.tailKeep ?? 1.0 }) : NaN
  const voice = ['wav', 'mp3', 'm4a'].map((e) => secs(path.join(root, 'audio', cutName, `${s}.${e}`))).find((x) => !Number.isNaN(x))
  if (Number.isNaN(clip)) { console.warn(`${s}: no clip, left at ${cut.durations[s]} s`); continue }
  const need = Math.max(clip, (voice ?? 0) + LEAD) + tail
  const d = Math.ceil(need * 10) / 10
  console.log(`${s}: clip ${clip.toFixed(1)} s, voice ${voice?.toFixed(1) ?? '-'} s -> ${d} s (was ${cut.durations[s]} s)`)
  cut.durations[s] = d
}
fs.writeFileSync(file, JSON.stringify(cfg, null, 2) + '\n')
const total = cut.scenes.reduce((a, s) => a + cut.durations[s], 0)
console.log(`${cutName}: ${total.toFixed(1)} s in total`)
