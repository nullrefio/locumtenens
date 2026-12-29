// How much of a recorded clip is worth keeping: everything up to its last visible change, plus a short tail.
// The screen recorder keeps the last frame on screen until the scene ends, so a scene whose page stops moving
// early (an offer sent, a message posted) ends in seconds of a frozen picture. This finds where it froze.
import { spawnSync } from 'node:child_process'

export const clipSeconds = (file) =>
  parseFloat(spawnSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', file], { encoding: 'utf8' }).stdout)

/** Seconds of `file` to keep: `keep` seconds past the start of a freeze that runs to the end, never less than `floor`. */
export function usefulSeconds(file, { keep = 1.0, floor = 2.5 } = {}) {
  const len = clipSeconds(file)
  const r = spawnSync(process.env.FFMPEG || 'ffmpeg', ['-hide_banner', '-nostats', '-i', file, '-vf', 'freezedetect=n=-85dB:d=0.6', '-an', '-f', 'null', '-'], { encoding: 'utf8' })
  const starts = [...r.stderr.matchAll(/freeze_start: ([0-9.]+)/g)].map((m) => parseFloat(m[1]))
  const ends = [...r.stderr.matchAll(/freeze_end: ([0-9.]+)/g)].map((m) => parseFloat(m[1]))
  if (!starts.length || starts.length === ends.length) return len // it moves right to the end
  const frozenFrom = starts[starts.length - 1]
  return Math.min(len, Math.max(frozenFrom + keep, floor))
}
