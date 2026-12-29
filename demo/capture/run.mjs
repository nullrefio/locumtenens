// Usage: node capture/run.mjs [--headed] [s1 s2 ... | Site | HireHub]
//   no scene names = every scene of the Site cut, in order (they share live state: s8 posts the job, s9 applies, ...)
//   HireHub          = the optional add-on cut; h2 needs --headed because you paste the token yourself
// Needs DEMO_PASSWORD (the demo accounts' password) and a Chrome on this machine (or CHROME_PATH).
import fs from 'node:fs'
import path from 'node:path'
import { launch, contextFor, Recorder, outRoot, cfg, baseUrl } from './lib.mjs'
import { scenes } from './scenes/index.mjs'

const args = process.argv.slice(2)
const headed = args.includes('--headed')
const names = args.filter((a) => !a.startsWith('--'))
const want = names.flatMap((n) => (cfg.cuts[n] ? cfg.cuts[n].scenes : [n]))
const list = want.length ? want : cfg.cuts.Site.scenes
const cutOf = (id) => Object.entries(cfg.cuts).find(([, c]) => c.scenes.includes(id))?.[0]

fs.mkdirSync(outRoot, { recursive: true })
console.log(`Recording ${baseUrl}${/localhost|127\.0\.0\.1/.test(baseUrl) ? '  <-- this is a local address' : ''}`)
const env = await launch({ headed })
let failed = 0
for (const id of list) {
  const scene = scenes[id]
  if (!scene) { console.error(`${id}: no such scene`); failed++; continue }
  if (scene.manual) { console.log(`${id}: record by hand -> capture/out/${id}.mp4. ${scene.manual}`); continue }
  const context = await contextFor(env, scene.role)
  const page = await context.newPage()
  page.setDefaultTimeout(12000) // fail in 12 s, not 30, when something is not on the page
  const rec = new Recorder(page, id)
  const t0 = Date.now()
  try {
    await rec.start()
    await scene.run({ page, rec, env })
    const info = await rec.stop()
    const target = cfg.cuts[cutOf(id)]?.durations[id]
    console.log(`${id}: ${info.seconds.toFixed(1)} s (scene length ${target} s), took ${((Date.now() - t0) / 1000).toFixed(0)} s`)
  } catch (e) {
    console.error(`${id} FAILED: ${e.message.split('\n')[0]}`)
    await page.screenshot({ path: path.join(outRoot, `${id}-failure.png`) }).catch(() => {})
    failed++
  } finally {
    await page.close()
  }
}
await env.browser.close()
process.exitCode = failed ? 1 : 0
