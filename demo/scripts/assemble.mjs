// Joins the captured scene clips (capture/out/<scene>.mp4) into one silent video per cut, each scene held
// to the length scenes.json gives it, and writes a captions file next to it.
//   node scripts/assemble.mjs [Site HireHub]     -> out/locumtenens-site.mp4 (+ .srt), out/locumtenens-hirehub.mp4
// A clip longer than its scene is sped up (at most 1.5x) and then trimmed; a shorter one holds its last frame.
// Scenes recorded by hand are picked up the same way: drop capture/out/<scene>.mp4 (any size, it is scaled to 1920x1080).
import fs from 'node:fs'
import path from 'node:path'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'
import { usefulSeconds } from './trim-lib.mjs'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const cfg = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'))
const vo = JSON.parse(fs.readFileSync(path.join(root, 'voiceover.json'), 'utf8'))
const clips = path.join(root, 'capture', 'out')
const out = path.join(root, 'out')
const MAX_SPEED = 1.5
const LEAD = 0.2
fs.mkdirSync(out, { recursive: true })

const run = (cmd, args) => {
  const r = spawnSync(cmd, args, { encoding: 'utf8' })
  if (r.status !== 0) throw new Error(`${cmd} failed: ${r.stderr}`)
  return r.stdout
}
const seconds = (f) => parseFloat(run('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f]))
const stamp = (t) => {
  const ms = Math.round(t * 1000)
  const p = (n, w = 2) => String(n).padStart(w, '0')
  return `${p(Math.floor(ms / 3600000))}:${p(Math.floor(ms / 60000) % 60)}:${p(Math.floor(ms / 1000) % 60)},${p(ms % 1000, 3)}`
}

const wanted = process.argv.slice(2).filter((a) => !a.startsWith('--'))
for (const [cut, { scenes, durations }] of Object.entries(cfg.cuts)) {
  if (wanted.length && !wanted.includes(cut)) continue
  const missing = scenes.filter((s) => !fs.existsSync(path.join(clips, `${s}.mp4`)))
  if (missing.length) {
    console.warn(`${cut}: skipped, no clip for ${missing.join(', ')} (capture them, or record by hand into capture/out/)`)
    continue
  }
  const tmp = path.join(out, `.${cut}`)
  fs.rmSync(tmp, { recursive: true, force: true })
  fs.mkdirSync(tmp, { recursive: true })
  const list = []
  const srt = []
  let t = 0
  scenes.forEach((s, i) => {
    const d = durations[s]
    const src = path.join(clips, `${s}.mp4`)
    // keep only up to the clip's last visible change plus a short tail (see trim-lib.mjs); --no-trim keeps it all
    const len = process.argv.includes('--no-trim') ? seconds(src) : usefulSeconds(src, { keep: cfg.tailKeep ?? 1.0 })
    const speed = len > d ? Math.min(MAX_SPEED, len / d) : 1
    if (len / speed > d + 0.05) console.warn(`${cut}/${s}: clip is ${len.toFixed(1)} s for a ${d} s scene, trimmed; shorten the scene's holds or lengthen its duration`)
    const vf = `setpts=PTS/${speed.toFixed(4)},scale=${cfg.viewport.width}:${cfg.viewport.height}:force_original_aspect_ratio=decrease,pad=${cfg.viewport.width}:${cfg.viewport.height}:(ow-iw)/2:(oh-ih)/2,fps=${cfg.fps},tpad=stop_mode=clone:stop_duration=${d},trim=duration=${d},setpts=PTS-STARTPTS,format=yuv420p`
    const file = path.join(tmp, `${String(i).padStart(2, '0')}-${s}.mp4`)
    run(process.env.FFMPEG || 'ffmpeg', ['-y', '-loglevel', 'error', '-t', String(len), '-i', src, '-an', '-vf', vf, '-c:v', 'libx264', '-crf', '14', '-preset', 'medium', file])
    list.push(`file '${path.basename(file)}'`)
    const line = vo.cuts[cut]?.[s]
    if (line) {
      const text = line.replace(/<sub alias="([^"]*)">[^<]*<\/sub>/g, '$1').replace(/<[^>]+>/g, '')
      srt.push(`${srt.length + 1}\n${stamp(t + LEAD)} --> ${stamp(t + d - 0.2)}\n${text}\n`)
    }
    t += d
  })
  fs.writeFileSync(path.join(tmp, 'list.txt'), list.join('\n') + '\n')
  const name = `locumtenens-${cut.toLowerCase()}`
  run(process.env.FFMPEG || 'ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', path.join(tmp, 'list.txt'), '-c', 'copy', '-movflags', '+faststart', path.join(out, `${name}.mp4`)])
  fs.writeFileSync(path.join(out, `${name}.srt`), srt.join('\n'))
  fs.rmSync(tmp, { recursive: true, force: true })
  console.log(`${name}.mp4  ${seconds(path.join(out, `${name}.mp4`)).toFixed(1)} s (expected ${t} s)`)
}
