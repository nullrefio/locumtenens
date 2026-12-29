// Shared capture helpers: browser, one signed-in context per role, DevTools screencast recorder,
// an on-page cursor, and the small interactions every scene uses.
import { chromium } from 'playwright-core'
import fs from 'node:fs'
import path from 'node:path'
import readline from 'node:readline/promises'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
export const root = path.resolve(here, '..')
export const cfg = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'))
export const baseUrl = (process.env.DEMO_BASE_URL || cfg.baseUrl).replace(/\/$/, '')
export const outRoot = path.join(root, 'capture', 'out')

export const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

/** Asks the person at the keyboard to do something by hand (paste a token), then waits for Enter. */
export async function ask(message) {
  const rl = readline.createInterface({ input: process.stdin, output: process.stdout })
  await rl.question(`\n>>> ${message}\n    Press Enter here when done. `)
  rl.close()
}

export async function launch({ headed = false } = {}) {
  // Real Chrome by default (Windows/macOS); set CHROME_PATH for another build.
  const browser = await chromium.launch({
    headless: !headed,
    ...(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : { channel: 'chrome' }),
    args: ['--hide-scrollbars', '--font-render-hinting=none'],
  })
  return { browser, contexts: new Map() }
}

// The cursor is a real element in the page, so the screencast captures it. It is redrawn after every
// navigation (a new document), so moves always start from where the last one ended.
const cursorScript = () => {
  const make = () => {
    if (document.getElementById('__demo_cursor') || !document.documentElement) return
    const c = document.createElement('div')
    c.id = '__demo_cursor'
    c.style.cssText = 'position:fixed;left:0;top:0;width:30px;height:30px;z-index:2147483647;pointer-events:none;transform:translate(-80px,-80px)'
    c.innerHTML = '<svg width="30" height="30" viewBox="0 0 24 24"><path d="M4 2l16 9-7 2 4 8-3 1-4-8-5 5z" fill="#fff" stroke="#111" stroke-width="1.4" stroke-linejoin="round"/></svg>'
    const ring = document.createElement('div')
    ring.id = '__demo_ring'
    ring.style.cssText = 'position:fixed;left:0;top:0;width:44px;height:44px;margin:-22px 0 0 -22px;border-radius:50%;border:3px solid #2563eb;z-index:2147483646;pointer-events:none;opacity:0;transform:translate(-80px,-80px)'
    document.documentElement.append(ring, c)
    window.__demoMove = (x, y, ms) => {
      c.style.transition = `transform ${ms}ms cubic-bezier(.4,0,.2,1)`
      c.style.transform = `translate(${x}px,${y}px)`
      ring.style.transition = 'none'
      ring.style.transform = `translate(${x}px,${y}px)`
    }
    window.__demoClick = () => {
      ring.style.transition = 'none'
      ring.style.opacity = '0.9'
      ring.style.scale = '0.5'
      requestAnimationFrame(() => {
        ring.style.transition = 'opacity 450ms ease-out, scale 450ms ease-out'
        ring.style.opacity = '0'
        ring.style.scale = '1.4'
      })
    }
  }
  document.addEventListener('DOMContentLoaded', make)
  if (document.readyState !== 'loading') make()
}

/** A context for one role. 'clinician' and 'facility' are signed in once with DEMO_PASSWORD; 'public' is not. */
export async function contextFor(env, role) {
  if (env.contexts.has(role)) return env.contexts.get(role)
  const context = await env.browser.newContext({
    viewport: cfg.viewport,
    deviceScaleFactor: 1,
    acceptDownloads: true,
    colorScheme: 'light',
    reducedMotion: 'no-preference',
  })
  await context.addInitScript(cursorScript)
  // Light theme, whatever the machine prefers: the site reads this key before it paints (index.html, lib/theme.tsx).
  await context.addInitScript(() => {
    try { localStorage.setItem('locumtenens.theme', 'light') } catch {}
  })
  if (role !== 'public') await signIn(context, role)
  env.contexts.set(role, context)
  return context
}

async function signIn(context, role) {
  const password = process.env.DEMO_PASSWORD
  if (!password) throw new Error('Set DEMO_PASSWORD to the demo accounts\' password (MockPassword in MockDataSeeder.cs) before capturing.')
  const page = await context.newPage()
  await page.goto(`${baseUrl}/${role}/login`, { waitUntil: 'domcontentloaded' })
  await page.getByLabel(role === 'clinician' ? 'Email' : 'Work email').fill(cfg.accounts[role].email)
  await page.getByLabel('Password').fill(password)
  await page.locator('button[type=submit]').click()
  await page.waitForURL((u) => u.pathname.startsWith(`/${role}`) && !u.pathname.includes('login'), { timeout: 30000 })
  await page.close()
}

/** Fails the capture when the page shows the dev host. */
export async function assertNoLocalhost(page, where) {
  const hit = await page.evaluate(() => /localhost|127\.0\.0\.1/i.test(document.body.innerText))
  if (hit) throw new Error(`"localhost" is visible in ${where}; this video must be recorded against the live site`)
}

/** The page has finished loading: network quiet, fonts ready, no skeleton placeholders left. */
export async function settled(page, ms = 400) {
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {})
  await page.evaluate(() => document.fonts.ready)
  await page.waitForFunction(() => !document.querySelector('[class*="skeleton"]'), null, { timeout: 15000 }).catch(() => {})
  await page.waitForTimeout(ms)
}

export class Recorder {
  constructor(page, name) {
    this.page = page
    this.name = name
    this.dir = path.join(outRoot, name)
    this.frames = []
    this.paused = false
    this.skipped = 0
    this.pausedAt = 0
    this.pos = { x: 960, y: 700 }
  }
  async start() {
    fs.rmSync(this.dir, { recursive: true, force: true })
    fs.mkdirSync(path.join(this.dir, 'frames'), { recursive: true })
    this.cdp = await this.page.context().newCDPSession(this.page)
    this.cdp.on('Page.screencastFrame', ({ data, metadata, sessionId }) => {
      this.cdp.send('Page.screencastFrameAck', { sessionId }).catch(() => {})
      if (this.paused) return
      this.frames.push({ t: metadata.timestamp - this.skipped, data })
    })
    await this.cdp.send('Page.startScreencast', { format: 'jpeg', quality: 92, everyNthFrame: 1 })
  }
  /** Stop collecting frames while the site loads or something is done off camera; the wait is cut out. */
  pause() {
    if (this.paused) return
    this.paused = true
    this.pausedAt = Date.now() / 1000
  }
  async resume() {
    if (!this.paused) return
    this.skipped += Date.now() / 1000 - this.pausedAt
    this.paused = false
    await this.place()
    // Force a repaint so the loaded state becomes a frame even if nothing else moves.
    await this.page.evaluate(() => { const d = document.documentElement; d.style.outline = '1px solid transparent'; requestAnimationFrame(() => { d.style.outline = '' }) })
    // A transparent outline paints nothing, so Chrome may send no frame and the last frame from before the pause
    // (a spinner, a half-filled form) gets held for the whole rest of the scene. Nudging the on-page cursor 1 px
    // and back is a visible change, so the loaded page always becomes a frame.
    await this.page.evaluate(async ([x, y]) => {
      window.__demoMove?.(x + 2, y + 2, 0)
      await new Promise((r) => setTimeout(r, 80))
      window.__demoMove?.(x, y, 0)
    }, [this.pos.x, this.pos.y]).catch(() => {})
  }
  async hold(ms) { await sleep(ms) }
  /** Puts the cursor back where it was (a navigation creates a fresh one off screen). */
  async place() {
    await this.page.evaluate(([x, y]) => window.__demoMove?.(x, y, 0), [this.pos.x, this.pos.y]).catch(() => {})
  }
  async stop() {
    const endT = Date.now() / 1000 - this.skipped
    await this.cdp.send('Page.stopScreencast').catch(() => {})
    const fr = this.frames
    if (!fr.length) throw new Error(`no frames for ${this.name}`)
    const list = []
    fr.forEach((f, i) => {
      const file = `f${String(i).padStart(5, '0')}.jpg`
      fs.writeFileSync(path.join(this.dir, 'frames', file), Buffer.from(f.data, 'base64'))
      const next = i + 1 < fr.length ? fr[i + 1].t : Math.max(endT, f.t + 0.4)
      list.push(`file 'frames/${file}'\nduration ${Math.max(0.001, next - f.t).toFixed(4)}`)
    })
    list.push(`file 'frames/f${String(fr.length - 1).padStart(5, '0')}.jpg'`)
    fs.writeFileSync(path.join(this.dir, 'list.txt'), list.join('\n') + '\n')
    const out = path.join(outRoot, `${this.name}.mp4`)
    const r = spawnSync(process.env.FFMPEG || 'ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', path.join(this.dir, 'list.txt'),
      '-vf', `fps=${cfg.fps},format=yuv420p`, '-c:v', 'libx264', '-crf', '10', '-preset', 'medium', '-movflags', '+faststart', out], { encoding: 'utf8' })
    if (r.error) throw new Error('Cannot run ffmpeg (' + r.error.code + '). Install it (winget install Gyan.FFmpeg), open a NEW terminal, or set $env:FFMPEG to the full path of ffmpeg.exe')
    if (r.status !== 0) throw new Error('ffmpeg failed: ' + r.stderr)
    fs.rmSync(path.join(this.dir, 'frames'), { recursive: true, force: true })
    const seconds = parseFloat(spawnSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', out], { encoding: 'utf8' }).stdout)
    return { file: out, seconds, frames: fr.length }
  }
}

// ---- interactions: the on-page cursor moves, then the real event fires ----
export async function center(loc) {
  await loc.scrollIntoViewIfNeeded()
  const b = await loc.boundingBox()
  if (!b) throw new Error('element has no box')
  return { x: b.x + b.width / 2, y: b.y + b.height / 2 }
}
export async function moveTo(rec, loc, ms = 800) {
  const c = await center(loc)
  await rec.page.evaluate(([x, y, d]) => window.__demoMove?.(x, y, d), [c.x, c.y, ms])
  rec.pos = c
  await sleep(ms)
  return c
}
export async function clickOn(rec, loc, ms = 800, { cut = false } = {}) {
  await moveTo(rec, loc, ms)
  await rec.page.evaluate(() => window.__demoClick?.()).catch(() => {})
  await sleep(150)
  // cut: the click starts a load; stop recording first so the loading frames never reach the clip.
  if (cut) rec.pause()
  await loc.click()
}
export async function typeSlow(rec, loc, text, delay = 55) {
  await clickOn(rec, loc, 600)
  // fill() the growing text instead of pressing keys: the site's inputs trim each keystroke, so a typed
  // space vanished ("LittleRock,AR" in s2). fill() sets the whole value, so spaces survive.
  for (let i = 1; i <= text.length; i++) {
    await loc.fill(text.slice(0, i))
    await sleep(delay)
  }
}
export async function smoothScroll(page, y, ms = 1500) {
  await page.evaluate(([to, d]) => new Promise((res) => {
    const from = window.scrollY, t0 = performance.now()
    const ease = (t) => (t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2)
    const step = (now) => {
      const t = Math.min(1, (now - t0) / d)
      window.scrollTo(0, from + (to - from) * ease(t))
      if (t < 1) requestAnimationFrame(step); else res()
    }
    requestAnimationFrame(step)
  }), [y, ms])
}
/** Opens a path off camera, waits for it to settle, and starts showing it. */
export async function show(page, rec, route) {
  rec.pause()
  await page.goto(baseUrl + route, { waitUntil: 'domcontentloaded' })
  await settled(page)
  const theme = await page.evaluate(() => document.documentElement.dataset.theme)
  if (theme !== 'light') throw new Error(`the page is in ${theme} mode, not light, at ${route}`)
  await rec.resume()
}
/** The next Tuesday-to-Thursday at the given hour, as a datetime-local value, a week or more away. */
export function futureSlot(dayOffset, hour) {
  const d = new Date()
  d.setDate(d.getDate() + 7 + dayOffset)
  d.setHours(hour, 0, 0, 0)
  const p = (n) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:00`
}
/** Opens the posting by title from the job board and applies with the suggested draft message. */
export async function applyToJob(page, rec, title) {
  await show(page, rec, '/jobs')
  // fill(), not key-by-key: the Keywords box drops spaces typed one at a time (seen live 2026-10-21)
  const kw = page.getByPlaceholder('Title, facility, job ID')
  await clickOn(rec, kw, 600)
  await kw.fill(title)
  await rec.hold(700)
  await page.keyboard.press('Enter')
  await settled(page, 800)
  const found = await page.locator('a[href*="/job-"]').first().waitFor({ timeout: 6000 }).then(() => true, () => false)
  if (!found) throw new Error(`the job search for "${title}" found nothing: the posting from s8 is not published, or the search cannot see it (check its status in Facility > Postings, and that the API is up to date)`)
  await clickOn(rec, page.locator('a[href*="/job-"]').first(), 800, { cut: true })
  await settled(page)
  await rec.resume()
  await rec.hold(1200)
  await clickOn(rec, page.locator('a, button', { hasText: /apply now/i }).first(), 800, { cut: true })
  await settled(page)
  await rec.resume()
  await clickOn(rec, page.getByRole('button', { name: /start from a draft/i }), 700)
  await rec.hold(1500)
  await clickOn(rec, page.locator('form button[type=submit]').last(), 800, { cut: true })
  await settled(page, 800)
  await rec.resume()
  await rec.hold(1200)
}
